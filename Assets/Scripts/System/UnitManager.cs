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
    public int bonusHit;            // 예측력 명중 보정치
    public int bonusCrit;           // 예측력 치명 보정치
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
        BattleEnded, // 전투 종료
        Busy // 일시중지

    }
    private InputState currentState = InputState.Idle;
    private Tile prevTile; // 이동 취소 시 되돌아갈 출발 타일 기억용

    private TurnHistory turnHistory = new TurnHistory();
    
    private ForesightGauge heroForesight;
    private bool isForesightBoostOn = false;
        
    private int boostTier = 0;
    

    // 현재 선택된 유닛의 이동 가능 타일 캐시
    private Dictionary<Tile, Tile> currentCameFrom = new Dictionary<Tile, Tile>();
    public event Action<bool> OnActionMenuToggled;


    // ui 임시
    public event Action<Tile> OnTileHovered;
    private Tile lastHoveredTile;
    public event Action<bool> OnBattleEnded;
    private List<Tile> attackableTiles = new List<Tile>();
    private List<Tile> highlightedTiles = new List<Tile>();
    public event Action<BattleForecast?> OnBattleForecastChanged;

    // 또 임시
    private bool isGlobalDangerOn = false;
    private HashSet<Tile> globalDangerTiles = new HashSet<Tile>();
    private void Start()
    {
        foreach (UnitSpawnInfo info in spawnList)
        {
            SpawnUnit(info);
        }
        RefreshGlobalDangerZone();
        BattleRNG.Init(System.Environment.TickCount);
    }

   

    private void Update()
    {
        if (turnManager.CurrentTurn != Faction.Player) return;
        if (Keyboard.current != null && Keyboard.current.zKey.wasPressedThisFrame && turnHistory.CanUndo)
        {
            RewindToSnapshot(turnHistory.Snapshots.Count - 2);
        }
        HandleTurnInput();
        HandleStateInput();
    
        //ui 임시
        Tile Hoveredtile = GetClickedTile();
        if(Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
        {
            ToggleGlobalDangerZone();
        }
        
        if(selectedUnit != null && currentState != InputState.Moving && currentState != InputState.BattleEnded)
        {
            if (Hoveredtile != null && Hoveredtile.occupyingUnit != null && selectedUnit.faction != Hoveredtile.occupyingUnit.faction)
            {
                OnHoverEnemy(selectedUnit, Hoveredtile.occupyingUnit, selectedUnit.CurrentTile);
            }
            else
            {
                OnBattleForecastChanged?.Invoke(null);
            }
        }
        else
        {
            OnBattleForecastChanged?.Invoke(null);
            OnTileHovered?.Invoke(Hoveredtile);
        }
        
    }

    

    private Unit SpawnUnit(
        UnitSpawnInfo info)
    {
        Tile targetTile = gridManager.GetTileAt(info.gridPos);
        if (targetTile == null || info.unitData == null) return null;

        Unit spawned = Instantiate(unitPrefab);
        spawned.faction = info.faction;
        spawned.Init(targetTile, info.unitData); // 스탯, 사거리, 외형 주입
        spawned.OnDied += HandleUnitDied;


        if(info.unitData.isProtagonist == true)
        {
            //주인공 전용 자원 붙이기
            ForesightGauge foresightGauge = spawned.gameObject.AddComponent<ForesightGauge>();
            foresightGauge.Init(info.unitData.baseMaxForesight, info.unitData.foresightRegen);
            heroForesight = foresightGauge;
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
        ClearHighlight();
        OnActionMenuToggled?.Invoke(false);
        isForesightBoostOn = false;
        currentState = newState;

        // 2. 새 상태에 진입할 때 초기 세팅 (매 프레임 Update에서 하지 않음!)
        switch (currentState)
        {
            case InputState.Idle:
                selectedUnit = null;
                return;
            case InputState.MoveSelecting:
                ShowMoveRange(selectedUnit);
                break;

            case InputState.ActionSelecting:
                OnActionMenuToggled?.Invoke(true);
                break;

            case InputState.TargetSelecting:
                ShowAttackRange(selectedUnit);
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
                ClearHighlight();
                selectedUnit = null;
                OnBattleForecastChanged?.Invoke(null);
            }
            return;
        }

        // 2. 우클릭 시: 조회 또는 조작 선택
        if (Mouse.current.rightButton.wasPressedThisFrame)
        {
            ClearHighlight();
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
                if(selectedUnit.faction == Faction.Enemy)
                {
                    ShowEnemyThreatRange(selectedUnit);
                    
                }
                ShowMoveRange(selectedUnit);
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
        RefreshGlobalDangerZone();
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
            if(heroForesight != null && heroForesight.CanSpend(1))
            {
                int nextTier = (boostTier + 1) % 3;
                if(nextTier == 0 || heroForesight.CanSpend(nextTier))
                {
                    boostTier =nextTier;
                }
            } //보너스 넣기 임시
        }
        else if(Mouse.current.leftButton.wasPressedThisFrame)
        {
            
            Tile selectedTile = GetClickedTile();
            if(selectedTile == null)
            {
                return;
            }
            Unit targetUnit = selectedTile.occupyingUnit;
            
            if(targetUnit == null)
            {
                return;

            }
            else if(targetUnit.faction == selectedUnit.faction )
            {   //우군 추가시 변경
                return;
            }
            else if(IsInAttackRange(selectedUnit, targetUnit))
            {
                // 공격 적용 부분
                ChangeState(InputState.Moving);//임시로 잠그기
                
                OnBattleForecastChanged?.Invoke(null);
                UnitCommand cmd = new UnitCommand
                    {
                        actor = selectedUnit,
                        originTile = prevTile,
                        destinationTile = selectedUnit.CurrentTile, // 옮기고 난 뒤니까 이거긴한데 추후 구조 변경시 수정필요
                        type = CommandType.Attack,        
                        targetUnit = targetUnit,   
                        bonusHit = boostTier * 5,
                        bonusCrit = boostTier * 5,           // 일단 대충 넣음
                    };
                SubmitCommand(cmd);
                
            }
        }
    }


    public void SubmitCommand(UnitCommand cmd) // 플레이어 유닛만 이거 호출하는 설계
    {
        int currentForesight = heroForesight != null ? heroForesight.Current : 0;
        

        // 2. 명령 종류에 따라 실제 연출 코루틴 분기
        switch (cmd.type)
        {
            case CommandType.Wait:
                StartCoroutine(ExecuteWaitRoutine(cmd));
                break;
            case CommandType.Attack:
                StartCoroutine(ExecuteAttackRoutine(cmd));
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
    


    /// <summary>
    /// 그래픽 관련
    
    /// </summary>
    /// // 하이라이트 켤 때는 무조건 이 함수로만 켜기
    private void HighlightTile(Tile tile, Color color, bool blendWithDanger = true)
    {
        if (tile == null) return;
        tile.SetHighlight(true, color, blendWithDanger);
        highlightedTiles.Add(tile);
    }
    private void ClearHighlight()
    {

        foreach (Tile t in highlightedTiles)
        {
            t.SetHighlight(false);
        }
        
        highlightedTiles.Clear();

    }

    private void ShowMoveRange(Unit unit)
    {
        if(unit == null)
        {
            return;
        }
        currentCameFrom = Pathfinder.GetReachableTiles(gridManager, unit.CurrentTile, unit);
        
        bool isPlayer = unit.faction == Faction.Player;

        foreach(Tile t in currentCameFrom.Keys)
        {
            HighlightTile(t, isPlayer ? Color.skyBlue : Color.orange, isPlayer);
            
        }
    }


    // TODO 2: OnSelectAttack() 안에서 호출할 ShowAttackRange() 구현
    // - gridManager의 모든 타일(또는 유닛 주변 사거리 내 좌표)을 순회
    // - 맨해튼 거리(Mathf.Abs(dx) + Mathf.Abs(dy))가 1 이상이고 selectedUnit.AttackRange 이하인 타일 찾기
    // - attackableTiles에 추가하고 빨간색 하이라이트 켜기
    private void ShowAttackRange(Unit unit)
    {
        attackableTiles.Clear();
        if(unit == null)
        {
            return;
        }
        int range = selectedUnit.AttackRange;
        Vector2Int center = selectedUnit.CurrentTile.GridPos;

        foreach (Vector2Int offset in selectedUnit.AttackOffsets)
        {
            Tile t = gridManager.GetTileAt(center + offset);
            {
                if( t != null)
                {
                    attackableTiles.Add(t);
                    HighlightTile(t, Color.red);
                }
            }
        }


    }

    private HashSet<Tile> GetThreatTiles(Unit enemy, Dictionary<Tile, Tile> reachableTiles = null)
    {
        HashSet<Tile> threatTiles = new HashSet<Tile>();
        if (enemy == null) return threatTiles;
        Dictionary<Tile,Tile> tiles = Pathfinder.GetReachableTiles(gridManager, enemy.CurrentTile, enemy);
        foreach(Tile t in tiles.Keys)
        {
            foreach(Vector2Int offset in enemy.AttackOffsets)
            {
                Tile attackTile = gridManager.GetTileAt(t.GridPos + offset);
                if(attackTile != null)
                {
                    threatTiles.Add(attackTile);
                }
            }
        }
        return threatTiles;
    }

    private void ShowEnemyThreatRange(Unit enemy)
    {
        
        if(enemy == null)
        {
            return;
        }
        currentCameFrom = Pathfinder.GetReachableTiles(gridManager, enemy.CurrentTile, enemy);
        HashSet<Tile> threatTiles = GetThreatTiles(enemy, currentCameFrom);
        foreach(Tile t in currentCameFrom.Keys)
        {
            HighlightTile(t, Color.orange, false);
            
        }
        threatTiles.ExceptWith(currentCameFrom.Keys);
        foreach (Tile t in threatTiles)
        {
            HighlightTile(t, Color.softRed, false);
        }
        
    }

     private void RefreshGlobalDangerZone()
    {
        if (isGlobalDangerOn)
        {
            foreach (Tile t in globalDangerTiles)
            {
                t.SetDangerHighlight(false);
            }
        }
        
        globalDangerTiles.Clear();

        foreach(Unit enemy in allUnits)
        {
            if(enemy != null && enemy.faction == Faction.Enemy)
            {
                globalDangerTiles.UnionWith(GetThreatTiles(enemy));
            }
        }

        if (isGlobalDangerOn)
        {
            ApplyGlobalDangerHighlight();
        }
    }
    private void ToggleGlobalDangerZone()
    {
        isGlobalDangerOn = !isGlobalDangerOn;
        if(isGlobalDangerOn == true)
        {
            ApplyGlobalDangerHighlight();
        }
        else
        {
            foreach (Tile t in globalDangerTiles)
            {
                t.SetDangerHighlight(false);
            }
        }
    }

    private void ApplyGlobalDangerHighlight()
    {
        foreach (Tile t in globalDangerTiles)
        {
            // 현재 선택/조회 하이라이트(하늘색 등)가 이미 칠해진 칸은 덮어쓰지 않음
            t.SetDangerHighlight(true);
        }
    }

    private void OnHoverEnemy(Unit selectedUnit, Unit hoveredEnemy, Tile previewTile)
    {
        BattleForecast forecast = CombatCalculator.Simulate(
            selectedUnit, hoveredEnemy, previewTile, hoveredEnemy.CurrentTile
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
            RefreshGlobalDangerZone();
            int currentForesight = heroForesight != null ? heroForesight.Current : 0;
            turnHistory.SaveSnapshot(allUnits, BattleRNG.Cursor, currentForesight, turnManager.TurnCount, null, null, $"{turnManager.TurnCount}턴 시작");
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

    private void HandleUnitDied(Unit deadUnit)
    {
        deadUnit.OnDied -= HandleUnitDied;
        if (deadUnit.CurrentTile != null)
            deadUnit.CurrentTile.occupyingUnit = null;
        
        allUnits.Remove(deadUnit);
        if(selectedUnit == deadUnit)
        {
            selectedUnit = null;
            ClearHighlight();
        }
        RefreshGlobalDangerZone();
        deadUnit.gameObject.SetActive(false); 
        CheckBattleResult();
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
        List<Unit> enemies = new List<Unit>();
        foreach (Unit u in allUnits)
        {
            if (u.faction == Faction.Enemy) enemies.Add(u);
        }

        foreach (Unit enemy in enemies)
        {
            if (enemy == null) continue; 
            if (enemy.TryGetComponent(out UnitAI unitAI) && unitAI.enabled)
            {
                
                AIAction action = EnemyAI.DecideAction(enemy, unitAI, gridManager, allUnits);
                if (action == null)
                {
                    Debug.Log("action null");
                    continue;
                }
                Tile enemyPrevTile = enemy.CurrentTile; //이전 위치 저장
                
                // 1. 제자리가 아닐 때만 이동 실행
                if (action.targetTile != enemy.CurrentTile)
                {
                    List<Tile> path = Pathfinder.GetPath(action.cameFrom, enemy.CurrentTile, action.targetTile);
                    enemy.MoveAlongPath(path);
                    yield return new WaitUntil(() => !enemy.IsMoving);
                }

                // 2. 공격 대상이 있으면 공격 실행
                if (action.targetUnit != null)
                {
                    UnitCommand cmd = new UnitCommand
                    {
                        actor = enemy,
                        originTile = enemyPrevTile,
                        destinationTile = enemy.CurrentTile, // 옮기고 난 뒤니까 이거긴한데 추후 구조 변경시 수정필요
                        type = CommandType.Attack,        
                        targetUnit = action.targetUnit,   
                        bonusHit = 0,           
                        bonusCrit = 0,           // 일단 대충 넣음
                    };
                    yield return StartCoroutine(ExecuteAttackRoutine(cmd));
                }//공격 아니면 wait 일단 넣어주겠음
                else
                {
                     UnitCommand cmd = new UnitCommand
                    {
                        actor = enemy,
                        originTile = enemyPrevTile,
                        destinationTile = enemy.CurrentTile, // 옮기고 난 뒤니까 이거긴한데 추후 구조 변경시 수정필요
                        type = CommandType.Wait,        
                        targetUnit = null,
                        bonusHit = 0,           
                        bonusCrit = 0,           // 일단 대충 넣음
                    };
                    yield return StartCoroutine(ExecuteWaitRoutine(cmd));
                }



                yield return new WaitForSeconds(0.3f);
                }
            
        }

        turnManager.EndTurn();


    }

    private IEnumerator ExecuteAttackRoutine(UnitCommand cmd)
    {
        
        BattleForecast forecast = CombatCalculator.Simulate(
        cmd.actor, cmd.targetUnit, cmd.actor.CurrentTile, cmd.targetUnit.CurrentTile
        );

        // 선공 피해 적용
        if(BattleRNG.NextRN() <= forecast.hitChance)
        {
            if(BattleRNG.NextRN() <= forecast.critChance)
            {
                cmd.targetUnit.TakeDamage(forecast.damage * 2); 
            }
            else
            {
                cmd.targetUnit.TakeDamage(forecast.damage );     
            }
        }
        else
        {
            //회피
        }
        yield return new WaitForSeconds(0.1f);

        // 방어자가 살아있고 반격 사거리 안이라면 반격 적용
        if (cmd.targetUnit != null && cmd.targetUnit.CurrentHp > 0 && forecast.canCounter)
        {
             if(BattleRNG.NextRN() <= forecast.counterHitChance)
            {
                if(BattleRNG.NextRN() <= forecast.counterCritChance)
                {
                    cmd.actor.TakeDamage(forecast.counterDamage * 2); 
                }
                else
                {
                    cmd.actor.TakeDamage(forecast.counterDamage );     
                }
            }
            else
            {
              //반격 회피   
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
        }
        selectedUnit = null;
        prevTile = null;
        ClearHighlight();
        RefreshGlobalDangerZone();

        // 모든 아군이 행동 완료했는지 체크 후 턴 종료 또는 Idle 복귀
        if (turnManager.CurrentTurn == Faction.Player)
        {
            prevTile = null;
            int currentForesight = heroForesight != null ? heroForesight.Current : 0;
            turnHistory.SaveSnapshot(allUnits, BattleRNG.Cursor, currentForesight, turnManager.TurnCount, null, null, $"{actor.name} 행동 후");
            if (AreAllUnitsActed(Faction.Player))
            {
                ChangeState(InputState.Busy);
                //turnManager.EndTurn(); 
            }
            else if (currentState != InputState.BattleEnded)
            {
                ChangeState(InputState.Idle); // 여기서 selectedUnit = null, ClearHighlight, 메뉴 닫기 한 번에 처리!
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
    private bool IsInAttackRange(Unit attacker, Unit target)
    {
        Vector2Int attackerPos = attacker.CurrentTile.GridPos;
        Vector2Int targetPos = target.CurrentTile.GridPos;
        
        if(attacker.AttackOffsets.Contains(targetPos - attackerPos))
        {
            return true;
        }
        else
        {
            return false;
        }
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
        ChangeState(InputState.Idle);
        OnBattleForecastChanged?.Invoke(null);
    }



    public void RewindToSnapshot(int index)
    {
        if (turnManager.CurrentTurn != Faction.Player) return;
        if (currentState == InputState.Moving || currentState == InputState.BattleEnded) return;
        

        TurnSnapshot snap = turnHistory.RewindTo(index);
        if (snap == null) return;
        int turnDiff = turnManager.TurnCount - snap.turnNumber;

        if (heroForesight != null)
        {
            if(heroForesight.CanSpend(1))
            {
                //heroForesight.RestoreState(snap.foresightPoint, heroForesight.CurrentMax);    
            }
            else
            {
                Debug.Log("예측력 고갈");
                return;
            }

            if(turnDiff == 0)
            {
                
            }
            else if(turnDiff > 0)
            {
                heroForesight.ApplyRewindPenalty(turnDiff, turnDiff * 2);
            }
            
        }

        


        // 1. 기존 타일 점유 정보 전부 초기화 (유닛 간 위치 교환 시 덮어쓰기 방지)
        foreach (Unit u in allUnits)
        {
            if (u != null && u.CurrentTile != null)
                u.CurrentTile.occupyingUnit = null;
        }

        // 2. 스냅샷 기준으로 유닛 상태 및 생존 여부 복원
        foreach (UnitSnapshot s in snap.units)
        {
            Unit u = s.unit;
            if (u == null) continue;

            if (s.isAlive)
            {
                // 죽어있던 유닛이 되살아나는 경우 목록과 사망 이벤트 복구
                if (!u.gameObject.activeSelf)
                {
                    u.gameObject.SetActive(true);
                    if (!allUnits.Contains(u)) allUnits.Add(u);
                    u.OnDied -= HandleUnitDied; // 중복 구독 방지
                    u.OnDied += HandleUnitDied;
                }

                Tile targetTile = gridManager.GetTileAt(s.gridPos);
                u.ReturnToTile(targetTile); // 좌표 이동 + CurrentTile + occupyingUnit 세팅
                u.SetHp(s.currentHp);       
                u.SetHasActed(s.hasActed);
            }
            else
            {
                // 스냅샷 시점에도 이미 죽어있던 유닛 처리
                if (u.gameObject.activeSelf)
                {
                    u.OnDied -= HandleUnitDied;
                    allUnits.Remove(u);
                    u.gameObject.SetActive(false);
                }
            }
        }

        // 3. 난수 커서, 예측력, UI 상태 복원
        BattleRNG.RestoreCursor(snap.rngCursor);
        heroForesight.RestoreState(snap.foresightPoint, heroForesight.CurrentMax);
        prevTile = null;
        OnBattleForecastChanged?.Invoke(null);
        ChangeState(InputState.Idle);
        RefreshGlobalDangerZone();
    }

    private void OnGUI()
    {
        GUIStyle boxStyle = new GUIStyle(GUI.skin.box);
        GUIStyle labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 15,
            richText = true 
        };
        GUI.Box(new Rect(15, 15, 320, 115), "", boxStyle);
        GUI.Label(new Rect(25, 22, 300, 25), $"상태: <b>{currentState}</b> | RNG 커서: {BattleRNG.Cursor}", labelStyle);
        GUI.Label(new Rect(25, 47, 300, 25), $"되감기(Z) 가능 횟수: <b>{turnHistory.Snapshots.Count-1}</b>", labelStyle);

        if (heroForesight != null)
        {
            GUI.Label(new Rect(25, 72, 300, 25),
                $"<color=#66CCFF>예측력: {heroForesight.Current} / {heroForesight.CurrentMax}</color> (턴당 +{heroForesight.RegenPerTurn})", labelStyle);
        }

        string boostText = boostTier == 0 ? "OFF" : $"<color=#FFD700>{boostTier}단계 (명중 +{boostTier * 15}%, 치명 +{boostTier * 10}% | 비용 {boostTier})</color>";
        GUI.Label(new Rect(25, 97, 300, 25), $"확률 보정(Q): {boostText}", labelStyle);

        
        Tile hovered = GetClickedTile();
        if (selectedUnit != null && hovered != null && hovered.occupyingUnit != null && hovered.occupyingUnit.faction != selectedUnit.faction)
        {
            BattleForecast f = CombatCalculator.Simulate(
                selectedUnit, hovered.occupyingUnit, selectedUnit.CurrentTile, hovered.occupyingUnit.CurrentTile,
                boostTier * 5, boostTier * 5
            );

            GUI.Box(new Rect(15, 140, 320, 90), "", boxStyle);
            GUI.Label(new Rect(25, 147, 300, 25), $"<b>[전투 예측]</b> 대상: {hovered.occupyingUnit.name}", labelStyle);
            GUI.Label(new Rect(25, 172, 300, 25), $"내 공격: 피해 {f.damage} | 명중 <b>{f.hitChance}%</b> | 치명 <b>{f.critChance}%</b>", labelStyle);

            string counterText = f.canCounter ? $"피해 {f.counterDamage} | 명중 {f.counterHitChance}% | 치명 {f.counterCritChance}%" : "반격 불가";
            GUI.Label(new Rect(25, 197, 300, 25), $"적 반격: {counterText}", labelStyle);
        }
        
    }
}