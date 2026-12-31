using UnityEngine.InputSystem;
using System.Collections.Generic;
using UnityEngine;
using System.Collections;
using System;
using UnityEngine.EventSystems;
using Unity.VisualScripting;
using UnityEngine.InputSystem.Controls;


public enum CommandType
{
    Wait,
    Attack,
    Skill,
    Item
}

public struct UnitCommand
{
    public Unit actor;              // 행동하는 유닛
    public Tile originTile;         // 이번 행동 시작 전 원래 위치 (취소/무르기 복원용!)
    public Tile destinationTile;    // 이동할 목적지 타일
    public CommandType type;        // 대기, 공격, 기술, 도구
    public Unit targetUnit;         // 대상 유닛 (대기면 null)
    public Tile targetTile; //대상 타일(빈 땅에 쏘는 기술같은거)
    public int bonusHit;            // 예측력 명중 보정치
    public int bonusCrit;           // 예측력 치명 보정치
    public SkillData skill;
}

[System.Serializable]
public struct UnitSpawnInfo
{
    public Vector2Int gridPos;
    public Faction faction;
    public UnitData unitData;
    public AIPersonality personality; // 플레이어 유닛이면 비워둠(None)
}
public class UnitManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GridManager gridManager;
    [SerializeField] private Unit unitPrefab;
    // 현재 조종(선택) 중인 유닛
    [SerializeField] private Unit selectedUnit;

    [SerializeField] private TurnManager turnManager;
    [SerializeField] private BattleUI battleUI;
    [SerializeField] private GridHighlighter gridHighlighter;
    [SerializeField] private RewindManager rewindManager;

    [Header("Stage Spawn List")]
    [SerializeField] private List<UnitSpawnInfo> spawnList = new List<UnitSpawnInfo>();

    private List<Unit> allUnits = new List<Unit>();

    public enum InputState
    {
        Idle,            // 아무것도 선택 안 함
        MoveSelecting,   // 유닛 선택됨 (이동 범위 표시 중)
        Moving,          // 이동 애니메이션 진행 중 (입력 차단)
        ActionSelecting, // 이동 완료 → 행동 고르는 중 (1: 공격, 2: 대기, 우클릭: 취소)
        TargetSelecting,  // 공격 대상 클릭 대기 중 (우클릭: 행동 선택으로 복귀),
        RewindSelecting, // 시간 역행 시점 선택 & 맵 미리보기 상태
        BattleEnded, // 전투 종료
        Busy // 일시중지

    }
    private InputState currentState = InputState.Idle;
    private Tile prevTile; // 이동 취소 시 되돌아갈 출발 타일 기억용

    private SkillData selectedSkill;
    

    // 주인공 유닛용
    private Unit heroUnit; 
    

    // 현재 선택된 유닛의 이동 가능 타일 캐시
    private Dictionary<Tile, Tile> currentCameFrom = new Dictionary<Tile, Tile>();
    public event Action<bool> OnActionMenuToggled;


    // ui 임시
    public event Action<Tile> OnTileHovered;
    private Tile lastHoveredTile;
    public event Action<bool> OnBattleEnded;
    
    public event Action<BattleForecast?> OnBattleForecastChanged;

    private void Start()
    {
        foreach (UnitSpawnInfo info in spawnList)
        {
            SpawnUnit(info);
        }
        gridHighlighter.RefreshGlobalDangerZone(allUnits);
        BattleRNG.Init(System.Environment.TickCount);
        rewindManager.Init(allUnits);
        
        selectedSkill = null; // 스킬 관련 초기오류?
    }

   

    private void Update()
    {
        if (turnManager.CurrentTurn != Faction.Player) return;

        if (currentState != InputState.BattleEnded)
        {
            HandleObservationInput();
        }

        if (currentState == InputState.RewindSelecting)
        {
            HandleRewindSelectingInput();
            return;
        } // 되돌리기 선택 및 취소 (나중에 바꾸기?)
        if (Keyboard.current != null && Keyboard.current.zKey.wasPressedThisFrame && rewindManager.CanUndo)
        {
            if (currentState == InputState.Idle || currentState == InputState.MoveSelecting || currentState == InputState.ActionSelecting)
            {
                EnterRewindSelecting();
                return;
            }
        }

        //임시
        if (selectedUnit != null && !selectedUnit.HasActed)
        {
            if (Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame)
            {
                ToggleTestSkill();
            }
        }
        
        HandleTurnInput();
        HandleStateInput();
    
    }
    private void ToggleTestSkill()
    { // target Selecting 같은거에서만 누를 수 있고, 취소/완료 시 selected skill 지우는거로 합시다
    
        gridHighlighter.ClearHighlight(); // 추후엔 공격범위랑 이동범위를 나눠서 하는게필요할듯
        if(currentState == InputState.MoveSelecting) gridHighlighter.ShowMoveRange(selectedUnit);
        if (selectedUnit.Skills == null || selectedUnit.Skills.Count == 0)
        {
            Debug.Log($"{selectedUnit.UnitName}: 장착된 스킬이 없습니다.");
            return;
        }
        if (selectedSkill == null)
        {
            selectedSkill = selectedUnit.Skills[0]; // 테스트용 첫 번째 스킬 선택
            if(currentState == InputState.TargetSelecting) gridHighlighter.ShowAttackRange(selectedUnit, selectedSkill.rangeOffsets);
            Debug.Log($"[스킬 모드 ON] {selectedSkill.skillName}");
        }
        else
        { 
            selectedSkill = null;
            if(currentState == InputState.TargetSelecting) gridHighlighter.ShowAttackRange(selectedUnit, selectedUnit.AttackOffsets);
            Debug.Log("[일반 공격 모드]");
        }
    }
        

    private Unit SpawnUnit(
        UnitSpawnInfo info)
    {
        Tile targetTile = gridManager.GetTileAt(info.gridPos);
        if (targetTile == null || info.unitData == null) return null;

        Unit spawned = Instantiate(unitPrefab);
        spawned.faction = info.faction;
        
        //중복 설치 방지
        if(targetTile.occupyingUnit == null)
        {
            spawned.Init(targetTile, info.unitData); // 스탯, 사거리, 외형 주입
        }
        else
        {   
            Queue<Tile> queue = new Queue<Tile>();
            queue.Enqueue(targetTile);
            while(queue.Count > 0)
            {
                
                var curTile = queue.Dequeue();

                List<Tile> neightbors = gridManager.GetNeighbors(curTile);
                
                foreach(Tile t in neightbors)
                {
                    if(spawned.GetMoveCost(t) != 99) break; // 벽 뚫고 생기진 않게 하긴 했지만 만약 놓을 자리가 정 없으면 문제가 됨, 추후에 그런 상황이 오면 소환 순서를 이월시키든 해줘야 더 좋을듯
                    if(t.occupyingUnit == null)
                    {
                        spawned.Init(t, info.unitData); // 스탯, 사거리, 외형 주입
                        queue.Clear();
                        break;
                    }
                    queue.Enqueue(t);
                }
            }
        }
        spawned.OnDied += HandleUnitDied;


        if(info.unitData.isProtagonist == true)
        {
            //주인공 전용 자원 붙이기
            ForesightGauge foresightGauge = spawned.gameObject.AddComponent<ForesightGauge>();
            foresightGauge.Init(info.unitData.baseMaxForesight, info.unitData.foresightRegen);
            heroUnit = spawned;

            rewindManager.heroUnit = spawned;
            rewindManager.heroForesight = foresightGauge;
        }
        // AI 성향이 지정된 경우에만 UnitAI 컴포넌트 부착
        if (info.personality != null)
        {
            UnitAI ai = spawned.gameObject.AddComponent<UnitAI>();
            ai.Init(info.personality);
        }

        allUnits.Add(spawned);
        return spawned;
    }
    private void HandleObservationInput()
    {
        if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
        {
            gridHighlighter.ToggleGlobalDangerZone();
        }

        if (Mouse.current == null) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        Tile hoveredTile = GetClickedTile();

        if (selectedUnit != null && currentState != InputState.Moving)
        {
            if (hoveredTile != null && hoveredTile.occupyingUnit != null && selectedUnit.faction != hoveredTile.occupyingUnit.faction)
            {
                OnHoverEnemy(selectedUnit, hoveredTile.occupyingUnit, selectedUnit.CurrentTile);
            }
            else
            {
                OnBattleForecastChanged?.Invoke(null);
            }
        }
        else
        {
            OnBattleForecastChanged?.Invoke(null);
            OnTileHovered?.Invoke(hoveredTile);
        }
    }

    private void HandleStateInput()
    {
        // TODO 2:
        // switch (currentState) 문으로 현재 상태에 맞는 아래 4개 함수 호출
        // (Moving 상태일 때는 아무 입력도 받지 않음)
        if(EventSystem.current.IsPointerOverGameObject()) return;
        switch(currentState)
        {
            case InputState.Idle :
                HandleIdleInput();
                break;
            case InputState.MoveSelecting : 
                HandleMoveSelectingInput();
                break;
              // 유닛 선택됨 (이동 범위 표시 중)
            case InputState.Moving :
                
                break;          // 이동 애니메이션 진행 중 (입력 차단
            case InputState.ActionSelecting :
                HandleActionSelectingInput();
                break;
                 // 이동 완료 → 행동 고르는 중 (1: 공격, 2: 대기, 우클릭: 취소)
            case InputState.TargetSelecting :
                HandleTargetSelectingInput();
                break;
            default :
                break;
        }
    }
    private void ChangeState(InputState newState)
    {
        // 1. 이전 상태를 빠져나갈 때 공통 정리 (상태가 바뀔 때 딱 1번만 실행)
        gridHighlighter.ClearHighlight();
        OnActionMenuToggled?.Invoke(false);
        currentState = newState;

        // 2. 새 상태에 진입할 때 초기 세팅 (매 프레임 Update에서 하지 않음!)
        switch (currentState)
        {
            case InputState.Idle:
                selectedUnit = null;
                selectedSkill = null; // 남의 스킬이 들어와서 꼬이는거 방지
                return;
            case InputState.MoveSelecting:
                currentCameFrom = gridHighlighter.ShowMoveRange(selectedUnit);
                break;

            case InputState.ActionSelecting:
                OnActionMenuToggled?.Invoke(true);
                break;

            case InputState.TargetSelecting:
                gridHighlighter.ShowAttackRange(selectedUnit, selectedSkill ? selectedSkill.rangeOffsets : null);
                break;
        }
    }



    private void HandleIdleInput()
    {
        if (Mouse.current == null) return;
        if (turnManager.CurrentTurn != Faction.Player) return;

        // 1. 빈 땅 좌클릭 시: 적군/행동완료 유닛 조회 상태 해제
        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            Tile clickedTile = GetClickedTile();
            if (clickedTile == null || clickedTile.occupyingUnit == null)
            {
                gridHighlighter.ClearHighlight();
                selectedUnit = null;
                OnBattleForecastChanged?.Invoke(null);
            }
            return;
        }

        // 2. 우클릭 시: 조회 또는 조작 선택
        if (Mouse.current.rightButton.wasPressedThisFrame)
        {
            gridHighlighter.ClearHighlight();
            OnBattleForecastChanged?.Invoke(null);

            Tile selectedTile = GetClickedTile();
            // 빈 땅이나 맵 바깥 우클릭 시 포커스 해제
            if (selectedTile == null || selectedTile.occupyingUnit == null)
            {
                selectedUnit = null;
                return;
            }

            //임시로 적군 두번우클릭시 해제되게
            if(selectedTile.occupyingUnit == selectedUnit && selectedUnit.faction == Faction.Enemy)
            {
                selectedUnit = null;
                return;
            }

            selectedUnit = selectedTile.occupyingUnit;

            if (selectedUnit.faction != Faction.Player || selectedUnit.HasActed)
            {
                if (selectedUnit.faction == Faction.Enemy)
                {
                    gridHighlighter.ShowEnemyThreatRange(selectedUnit);
                }
                else if (selectedUnit.faction == Faction.Player)
                {
                    gridHighlighter.ShowMoveRange(selectedUnit);
                }
                return;
            }

            // 조작 가능한 아군일 때만 MoveSelecting 진입 (ChangeState 안에서 ShowMoveRange 1번만 호출됨)
            prevTile = selectedUnit.CurrentTile;
            ChangeState(InputState.MoveSelecting);
        }
    }

    private void HandleMoveSelectingInput()
    {
        if (Mouse.current == null) return;
        if (turnManager.CurrentTurn != Faction.Player) return;
        
        
        if (Mouse.current.rightButton.wasPressedThisFrame)
        {
            selectedUnit = null;
            ChangeState(InputState.Idle);
        }
        else if(Mouse.current.leftButton.wasPressedThisFrame)
        {
            
            if(selectedUnit.HasActed == true)
            {
                return;
            }
            Tile selectedTile = GetClickedTile();

            if(selectedTile == selectedUnit.CurrentTile)
            {
                ChangeState(InputState.ActionSelecting);
                return;
            }
            else if(selectedUnit.CanMoveTo(selectedTile) && currentCameFrom.ContainsKey(selectedTile))
            {
                List<Tile> path = Pathfinder.GetPath(currentCameFrom, selectedUnit.CurrentTile, selectedTile);
                
                StartCoroutine(MoveAndEnterActionPhase(path));
                
                
                Debug.Log("유닛 이동");
            }

        }   
    }

    private IEnumerator MoveAndEnterActionPhase(List<Tile> path)
    {
        ChangeState(InputState.Moving);
        selectedUnit.MoveAlongPath(path);
        yield return new WaitUntil(() => !selectedUnit.IsMoving);
        gridHighlighter.RefreshGlobalDangerZone(allUnits);
        ChangeState(InputState.ActionSelecting);
        
        
    }

    private void HandleActionSelectingInput()
    {
        
        if (Mouse.current == null) return;

        // UI 바깥쪽을 좌클릭하거나 우클릭하면 이동 취소
        if (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame)
        {
            OnCancelMove();
        }
    }

    private void HandleTargetSelectingInput()
    {
        if(Mouse.current.rightButton.wasPressedThisFrame)
        {
            ChangeState(InputState.ActionSelecting);
            Debug.Log("공격 취소");
        }
        else if((Keyboard.current.qKey.wasPressedThisFrame))
        {
            rewindManager.ForesightBoost(); //보너스 넣기 임시
        }
        else if(Mouse.current.leftButton.wasPressedThisFrame)
        {
            
            Tile selectedTile = GetClickedTile();
            if(selectedTile == null)
            {
                return;
            }
            Unit targetUnit = selectedTile.occupyingUnit;
            Tile targetTile = selectedTile;
            
            // 지운 조건 : selected Unit null 체크랑 우군 체크
            
            if(selectedSkill == null && IsInRange(selectedUnit, targetTile))
            {
                // 일반 공격 적용 부분
                ChangeState(InputState.Moving);//임시로 잠그기
                
                OnBattleForecastChanged?.Invoke(null);
                UnitCommand cmd = new UnitCommand
                    {
                        actor = selectedUnit,
                        originTile = prevTile,
                        destinationTile = selectedUnit.CurrentTile, // 옮기고 난 뒤니까 이거긴한데 추후 구조 변경시 수정필요
                        type = CommandType.Attack,        
                        targetUnit = targetUnit,   
                        targetTile = targetTile,
                        bonusHit = rewindManager.GetBoostTier() * 5,
                        bonusCrit = rewindManager.GetBoostTier() * 5,           // 일단 대충 넣음
                    };
                SubmitCommand(cmd);
                
            }
            else if(selectedSkill != null && IsInRange(selectedUnit, targetTile, selectedSkill.rangeOffsets) && IsValidSkillTarget(selectedSkill, selectedUnit, targetTile))
            {
                // 스킬 공격 적용 부분
                ChangeState(InputState.Moving);//임시로 잠그기
                
                OnBattleForecastChanged?.Invoke(null);
                UnitCommand cmd = new UnitCommand
                    {
                        actor = selectedUnit,
                        originTile = prevTile,
                        destinationTile = selectedUnit.CurrentTile, // 옮기고 난 뒤니까 이거긴한데 추후 구조 변경시 수정필요
                        type = CommandType.Skill,        
                        targetUnit = targetUnit,   
                        targetTile = targetTile,
                        bonusHit = rewindManager.GetBoostTier() * 5,
                        bonusCrit = rewindManager.GetBoostTier() * 5,           // 일단 대충 넣음
                        skill = selectedSkill
                    };
                SubmitCommand(cmd);
                
            }
        }
    }


    public void SubmitCommand(UnitCommand cmd) // 플레이어 유닛만 이거 호출하는 설계
    {
        

        // 2. 명령 종류에 따라 실제 연출 코루틴 분기
        switch (cmd.type)
        {
            case CommandType.Wait:
                StartCoroutine(ExecuteWaitRoutine(cmd));
                break;
            case CommandType.Attack:
                StartCoroutine(ExecuteAttackRoutine(cmd));
                break;
            case CommandType.Skill:
                StartCoroutine(ExecuteSkillRoutine(cmd));
                break;
            // 나중에 Skill, Item이 추가되어도 여기에 case만 한 줄씩 늘리면 스냅샷은 자동 적용!
        }
    }
    
    
    

    //턴 관련
    
    private void HandleTurnInput()
    {
        //임시
        if (turnManager.CurrentTurn != Faction.Player) return;
        if (currentState == InputState.Idle && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            turnManager.EndTurn();
        }
    }
    


    

    

    private void OnHoverEnemy(Unit selectedUnit, Unit hoveredEnemy, Tile previewTile)
    { //호버용으로 띄우는거인데, bonus hit 공식같은거 바꿀 때 여기도 적용? 
    //지금 보면 selectedSkill이 
        BattleForecast forecast = CombatCalculator.Simulate(
            selectedUnit, hoveredEnemy, previewTile, hoveredEnemy.CurrentTile,
            rewindManager.GetBoostTier() * 5,rewindManager.GetBoostTier() * 5,
            selectedSkill
        );
        OnBattleForecastChanged?.Invoke(forecast);
    }


    // 이벤트 관련
    private void OnEnable()
    {
        if(turnManager != null)
        {
            turnManager.OnTurnStarted += HandleTurnStarted;
            turnManager.OnTurnEnded += HandleTurnEnded;
            rewindManager.OnUnitAliveStateChanged +=HandleUnitAliveStateChanged;
            
        }
    }

    private void OnDisable()
    {
        // TODO 4:
        // 오브젝트 비활성화/파괴 시 메모리 누수 및 에러 방지를 위해 구독 해제(-=)하기
        if(turnManager != null)
        {
            turnManager.OnTurnStarted -= HandleTurnStarted;
            turnManager.OnTurnEnded -= HandleTurnEnded;
            rewindManager.OnUnitAliveStateChanged -=HandleUnitAliveStateChanged;
        }
    }

    

    private void HandleTurnStarted(Faction faction)
    {
        foreach(Unit unit in allUnits)
        {
            if(faction == unit.faction)
            {
                unit.NotifyTurnStart();
            }
        }

        if(faction == Faction.Enemy)
        {
            StartCoroutine(EnemyTurnRoutine());
        }
        else if(faction == Faction.Player)
        {
            gridHighlighter.RefreshGlobalDangerZone(allUnits);
            
            rewindManager.SaveSnapshot(allUnits, null, null, $"{turnManager.TurnCount}턴 시작");
        }
    }

    private void HandleTurnEnded(Faction faction)
    {
        // TODO 6:
        // 기존 하이라이트 끄기(ClearHighlight) 및 selectedUnit = null로 선택 해제
        foreach(Unit unit in allUnits)
        {
            if(faction == unit.faction)
            {
                unit.NotifyTurnEnd();
            }
        }

        OnBattleForecastChanged?.Invoke(null);
        ResetUnits(faction);
        ChangeState(InputState.Idle);
        selectedUnit = null;

        
    }

    private void HandleUnitDied(Unit deadUnit, Unit killerUnit)
    {
        deadUnit.OnDied -= HandleUnitDied;
        if (deadUnit.CurrentTile != null)
            deadUnit.CurrentTile.occupyingUnit = null;
        
        allUnits.Remove(deadUnit);
        if(selectedUnit == deadUnit)
        {
            selectedUnit = null;
            gridHighlighter.ClearHighlight();
        }

        //막타 경험치
        if (killerUnit != null && killerUnit.faction == Faction.Player && killerUnit.Stats != null)
        {
            killerUnit.Stats.AddExp(100);
            Debug.Log($"{killerUnit.UnitName} 레벨업! 현재 Lv.{killerUnit.Stats.Level}");
        }


        gridHighlighter.RefreshGlobalDangerZone(allUnits);
        deadUnit.gameObject.SetActive(false); 
        CheckBattleResult();
    }

    private void HandleUnitAliveStateChanged(Unit unit, bool isAlive)
    {
        if (isAlive)
        {
            if (!allUnits.Contains(unit)) allUnits.Add(unit);
            unit.OnDied -= HandleUnitDied;
            unit.OnDied += HandleUnitDied;
        }
        else
        {
            unit.OnDied -= HandleUnitDied;
            allUnits.Remove(unit);
        }
    }


    private Tile GetClickedTile()
    {
        Vector2 mousePos = Mouse.current.position.ReadValue();
        Vector3 worldPos = Camera.main.ScreenToWorldPoint(mousePos);
        Vector2Int pos = gridManager.WorldToGrid(worldPos);
        return gridManager.GetTileAt(pos);
    }





    private void ResetUnits(Faction faction)
    {
        // TODO 7:
        // allUnits를 순회하며 unit.faction == faction인 유닛만 sethasacted(false) 호출
        foreach(Unit u in allUnits)
        {
            if(u.faction == faction)
            {
                u.SetHasActed(false);
            }
        }
    }

    private IEnumerator EnemyTurnRoutine()
    {
        yield return new WaitForSeconds(0.5f);

        // 아군이 죽어서 allUnits가 바뀌어도 에러 안 나게 복사본으로 순회
        List<AIAction> turnPlan = BeamSearchAI.BuildTurnPlan(gridManager, allUnits, Faction.Enemy, beamWidth: 4);
        // 2. 계산된 순서대로 실제 이동 및 스킬/공격 연출 재생
        foreach (AIAction action in turnPlan)
        {
            Unit enemy = action.actor;
            // 앞선 행동의 반격 등으로 이미 사망했으면 스킵
            if (enemy == null || enemy.CurrentHp <= 0) continue;

            Tile enemyPrevTile = enemy.CurrentTile;

            // 제자리가 아닐 때만 이동 실행
            if (action.moveTile != null && action.moveTile != enemy.CurrentTile)
            {
                List<Tile> path = Pathfinder.GetPath(action.cameFrom, enemy.CurrentTile, action.moveTile);
                enemy.MoveAlongPath(path);
                yield return new WaitUntil(() => !enemy.IsMoving);
            }
            
            bool hasUnitTarget = action.targetUnit != null && action.targetUnit.CurrentHp > 0;
            
            bool hasTileSkill = action.skill != null && action.skill.targetType == SkillTargetType.Tile && action.targetTile != null;
            // 공격 대상이 아직 살아있을 때만 공격/스킬 실행 (이미 죽었으면 대기 처리)
            if (hasUnitTarget || hasTileSkill)
            {
                UnitCommand cmd = new UnitCommand
                {
                    actor = enemy,
                    originTile = enemyPrevTile,
                    destinationTile = enemy.CurrentTile,
                    type = action.skill != null ? CommandType.Skill : CommandType.Attack,
                    targetUnit = action.targetUnit,
                    targetTile = action.targetUnit.CurrentTile,
                    bonusHit = 0,
                    bonusCrit = 0,
                    skill = action.skill
                };

                if (cmd.type == CommandType.Skill)
                    yield return StartCoroutine(ExecuteSkillRoutine(cmd));
                else
                    yield return StartCoroutine(ExecuteAttackRoutine(cmd));
            }
            else
            {
                UnitCommand cmd = new UnitCommand
                {
                    actor = enemy,
                    originTile = enemyPrevTile,
                    destinationTile = enemy.CurrentTile,
                    type = CommandType.Wait,
                    targetUnit = null,
                    bonusHit = 0,
                    bonusCrit = 0,
                };
                yield return StartCoroutine(ExecuteWaitRoutine(cmd));
            }

            yield return new WaitForSeconds(0.3f);
        }

        turnManager.EndTurn();

    }
    private IEnumerator ExecuteSkillRoutine(UnitCommand cmd)
    {
        if(cmd.skill == null)
        {
            Debug.Log("스킬 미지정");
            yield break;

        }
        if(cmd.skill.targetType != SkillTargetType.Enemy)
        { //힐이나 버프같은거?
            foreach (Tile tile in cmd.skill.GetAffectedTiles(cmd.targetTile, gridManager))
            {
                if (tile.occupyingUnit == null) continue;
                foreach (SkillEffect effect in cmd.skill.effects)
                    effect.Apply(cmd.actor, tile.occupyingUnit, tile, gridManager);
            }
            yield return new WaitForSeconds(0.3f);
            CompleteUnitAction(cmd.actor);
            yield break;
        }

        

        Tile centerTile = cmd.targetTile != null ? cmd.targetTile : cmd.targetUnit.CurrentTile;
        bool anyHit = false;

        BattleForecast forecast = CombatCalculator.Simulate(
        cmd.actor, cmd.targetUnit, cmd.actor.CurrentTile, cmd.targetUnit.CurrentTile, cmd.bonusHit, cmd.bonusCrit, cmd.skill
        );
        
        foreach (SkillEffect effect in cmd.skill.effects)
        { //데미지 적용 부분
            if (effect is DamageEffect dmgEffect)
            {
                int singleDamage = dmgEffect.CalculateDamageEffect(cmd.actor, cmd.targetUnit);

                for (int i = 0; i < dmgEffect.hitCount; i++)
                {
                    if (cmd.targetUnit.CurrentHp <= 0) break;

                    if (BattleRNG.NextRN() <= forecast.hitChance)
                    {
                        anyHit = true;
                        bool isCrit = BattleRNG.NextRN() <= forecast.critChance;
                        int finalDamage = isCrit ? singleDamage * 2 : singleDamage;
                        cmd.targetUnit.TakeDamage(finalDamage, cmd.actor);
                    }
                }
            }
        }


        bool hasDamageEffect = cmd.skill.effects.Exists(e => e is DamageEffect);
        bool canApplySubEffects = hasDamageEffect ? anyHit : (BattleRNG.NextRN() <= forecast.hitChance);

        if (canApplySubEffects && cmd.targetUnit.CurrentHp > 0)
        { //1타라도 명중시 일단 부가효과 적용? 다단히트 기술에 대한 설꼐는 나중에 고민. 일단은 뎀없는 스킬 예외처리
             foreach (SkillEffect effect in cmd.skill.effects)
            {
                if (effect is DamageEffect) continue;
                effect.Apply(cmd.actor, cmd.targetUnit, centerTile, gridManager);
            }
        }


        yield return new WaitForSeconds(0.3f);
        CompleteUnitAction(cmd.actor);
    }


    private IEnumerator ExecuteAttackRoutine(UnitCommand cmd)
    {
       

        BattleForecast forecast = CombatCalculator.Simulate(
        cmd.actor, cmd.targetUnit, cmd.actor.CurrentTile, cmd.targetUnit.CurrentTile, rewindManager.GetBoostTier()* 5,rewindManager.GetBoostTier()* 5
        );


        if (BattleRNG.NextRN() <= forecast.hitChance)
        {
            bool isCrit = BattleRNG.NextRN() <= forecast.critChance;
            int finalDamage = isCrit ? forecast.damage * 2 : forecast.damage;
            cmd.targetUnit.TakeDamage(finalDamage, cmd.actor);

            
        }
        else
        {
            Debug.Log("회피");
        }

        yield return new WaitForSeconds(0.1f);

        // 방어자가 살아있고 반격 사거리 안이라면 반격 적용
        if (cmd.targetUnit != null && cmd.targetUnit.CurrentHp > 0 && forecast.canCounter)
        {
             if(BattleRNG.NextRN() <= forecast.counterHitChance)
            {
                bool isCrit = BattleRNG.NextRN() <= forecast.counterCritChance;
                int finalDamage = isCrit ? forecast.counterDamage * 2 : forecast.counterDamage;
                cmd.actor.TakeDamage(finalDamage, cmd.targetUnit);
            }
            else
            {
              Debug.Log("반격 회피");
            }            
            yield return new WaitForSeconds(0.1f);
        }

        
        CompleteUnitAction(cmd.actor);
    

    }

    private IEnumerator ExecuteWaitRoutine(UnitCommand cmd)
    {
        CompleteUnitAction(cmd.actor);
        yield break; // 일단 자동 종료
    }


    private void CompleteUnitAction(Unit actor)
    { //행동 완료시 할 거.
        if(actor != null)
        { // 반격에 의해 공격자가 사망했을 수 있으므로 null 체크 후 처리 => 나중에 그냥 active false로 수정해주기
            actor.SetHasActed(true);
            if (actor.CurrentHp > 0)
            {
                actor.NotifyActionEnd();// 행동 종료 체크
                    
            }
            
        }
        selectedUnit = null;
        prevTile = null;
        gridHighlighter.ClearHighlight();
        gridHighlighter.RefreshGlobalDangerZone(allUnits);

        // 모든 아군이 행동 완료했는지 체크 후 턴 종료 또는 Idle 복귀
        if (turnManager.CurrentTurn == Faction.Player)
        {
            prevTile = null;
            rewindManager.SaveSnapshot(allUnits, null, null, $"{actor.name} 행동 후");
            if (AreAllUnitsActed(Faction.Player))
            {
                ChangeState(InputState.Idle);
                //turnManager.EndTurn(); 
            }
            else if (currentState != InputState.BattleEnded)
            {
                ChangeState(InputState.Idle); // 
            }
        }
    }

    private bool AreAllUnitsActed(Faction faction)
    {
        bool ret = true;
        foreach(Unit u in allUnits)
        {
            if(u.faction == faction && u.HasActed == false)
            {
                return false;
            }
        }
        return ret;
    }


    // 조건 체크 함수 들?
    private bool IsInRange(Unit caster, Tile targetTile, List<Vector2Int> givenOffsets = null)
    { // target unit 대신 tile로 설정해서 범용적으로 쓰게끔 하기
        if (caster == null || targetTile == null) return false;
        Vector2Int diff = targetTile.GridPos - caster.CurrentTile.GridPos;
        List<Vector2Int> offsets = givenOffsets ?? caster.AttackOffsets;
        return offsets.Contains(diff);
    }
    

    private bool IsValidSkillTarget(SkillData skill, Unit caster, Tile targetTile)
    { // 스킬 타깃 대상이 되는지 체크하는 함수
        if (skill == null || caster == null || targetTile == null) return false;
        Unit target = targetTile.occupyingUnit;

        return skill.targetType switch
        {
            SkillTargetType.Enemy => target != null && target.faction != caster.faction,
            SkillTargetType.Ally  => target != null && target.faction == caster.faction,
            SkillTargetType.Self  => target == caster,
            SkillTargetType.Tile  => true,
            _ => false
        };
    }


    private void CheckBattleResult()
    {
        int numEnemy =0, numPlayer = 0;
        foreach(Unit u in allUnits)
        {
            if(u.faction == Faction.Player)
            {
                numPlayer++;
            }
            else if(u.faction == Faction.Enemy)
            {
                numEnemy++;
            }
        }
        if(numEnemy == 0)
        {
            ChangeState(InputState.BattleEnded);
            StopAllCoroutines();
            OnBattleEnded?.Invoke(true);
        }
        else if(numPlayer ==0)
        {
            ChangeState(InputState.BattleEnded);
            StopAllCoroutines();
            OnBattleEnded?.Invoke(false);
        }
    }







    public void OnSelectAttack()
    {
        if (selectedUnit == null) return;
        ChangeState(InputState.TargetSelecting);
    }

    public void OnSelectWait()
    {
        if (selectedUnit == null) return;
        UnitCommand cmd = new UnitCommand
        {
            actor = selectedUnit,
            originTile = prevTile,
            destinationTile = selectedUnit.CurrentTile, // 옮기고 난 뒤니까 이거긴한데 추후 구조 변경시 수정필요
            type = CommandType.Wait,        
            targetUnit = null,   
            bonusHit = 0,           
            bonusCrit = 0,           // 일단 대충 넣음
        };
        SubmitCommand(cmd);

    }

    public void OnCancelMove()
    {
        selectedUnit.ReturnToTile(prevTile);
        selectedUnit = null;
        gridHighlighter.RefreshGlobalDangerZone(allUnits); //귀환하면서 바뀐거 고려
        ChangeState(InputState.Idle);
        OnBattleForecastChanged?.Invoke(null);
    }

    


    private void EnterRewindSelecting()
    {
        // 이동 후 행동 고르던 중(ActionSelecting)에 Z를 눌렀다면 미확정 이동부터 원위치
        if (currentState == InputState.ActionSelecting && selectedUnit != null && prevTile != null)
        {
            selectedUnit.ReturnToTile(prevTile);
        }

        selectedUnit = null;
        prevTile = null;
        OnBattleForecastChanged?.Invoke(null);

        ChangeState(InputState.RewindSelecting);
        rewindManager.ApplySnapshotVisuals(); // 기본
        
    }
    private void HandleRewindSelectingInput()
    {
        if (Keyboard.current == null) return;

       
        // Z키 / ESC 
        if (Keyboard.current.zKey.wasPressedThisFrame || Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                rewindManager.CancelRewind();
                ChangeState(InputState.Idle);
                return;
            }

        // 2. 위/아래 방향키(또는 W/S)로 과거 시점 탐색 + 실시간 맵 미리보기
        if (Keyboard.current.upArrowKey.wasPressedThisFrame || Keyboard.current.wKey.wasPressedThisFrame)
        {
            rewindManager.UpSnapIndex();
        }
        else if (Keyboard.current.downArrowKey.wasPressedThisFrame || Keyboard.current.sKey.wasPressedThisFrame)
        {
            rewindManager.DownSnapIndex();
        }

        // 3. Enter 키로 최종 확정
        if (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame)
        {
            if(rewindManager.ConfirmRewind())
            {
                ChangeState(InputState.Idle);
            }
        }
    }

    
    
    private void OnGUI()
    {
        GUIStyle boxStyle = new GUIStyle(GUI.skin.box);
        GUIStyle labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 15,
            richText = true
        };

        GUI.Box(new Rect(15, 15, 320, 135), "", boxStyle);
        GUI.Label(new Rect(25, 22, 300, 25), $"상태: <b>{currentState}</b> | RNG 커서: {BattleRNG.Cursor}", labelStyle);
        GUI.Label(new Rect(25, 47, 300, 25), $"되감기(Z) 가능 횟수: <b>{rewindManager.Snapshots - 1}</b>", labelStyle);

        if (rewindManager.heroForesight != null && heroUnit != null)
        {
            bool isExhausted = heroUnit.Status != null && heroUnit.Status.HasStatus(StatusType.Exhausted);
            GUI.Label(new Rect(25, 72, 300, 25),
                $"<color=#66CCFF>예측력: {rewindManager.heroForesight.Current} / {rewindManager.heroForesight.CurrentMax}</color> (턴당 +{rewindManager.heroForesight.RegenPerTurn})", labelStyle);

            GUI.Label(new Rect(25, 97, 300, 25),
                $"탈진: <b>{(isExhausted ? "<color=#FF6666>ON</color>" : "OFF")}</b> | 주인공 공/방: {heroUnit.Atk}/{heroUnit.Def}", labelStyle);
        }

        int tier = rewindManager.GetBoostTier();
        string boostText = tier == 0 ? "OFF" : $"<color=#FFD700>{tier}단계 (명중 +{tier * 15}%, 치명 +{tier * 10}% | 비용 {tier})</color>";
        GUI.Label(new Rect(25, 122, 300, 25), $"확률 보정(Q): {boostText}", labelStyle);

        Tile hovered = GetClickedTile();
        if (selectedUnit != null && hovered != null && hovered.occupyingUnit != null && hovered.occupyingUnit.faction != selectedUnit.faction)
        {
            BattleForecast f = CombatCalculator.Simulate(
                selectedUnit, hovered.occupyingUnit, selectedUnit.CurrentTile, hovered.occupyingUnit.CurrentTile,
                tier * 5, tier * 5, selectedSkill
            );

            GUI.Box(new Rect(15, 160, 320, 90), "", boxStyle);
            GUI.Label(new Rect(25, 167, 300, 25), $"<b>[전투 예측]</b> 대상: {hovered.occupyingUnit.name}", labelStyle);
            GUI.Label(new Rect(25, 192, 300, 25), $"내 공격: 피해 {f.damage} | 명중 <b>{f.hitChance}%</b> | 치명 <b>{f.critChance}%</b>", labelStyle);

            string counterText = f.canCounter ? $"피해 {f.counterDamage} | 명중 {f.counterHitChance}% | 치명 {f.counterCritChance}%" : "반격 불가";
            GUI.Label(new Rect(25, 217, 300, 25), $"적 반격: {counterText}", labelStyle);
        }
    }
}