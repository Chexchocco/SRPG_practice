using UnityEngine;
using System;
using UnityEngine.UI;
using System.Collections; 
using System.Collections.Generic;
using UnityEngine.InputSystem;
using Unity.VisualScripting;


public enum Faction { Player, Enemy}
public class Unit : MonoBehaviour
{

    [Header("Unit Info")]
    public Faction faction = Faction.Player;

    [SerializeField] private UnitData unitData;
    [SerializeField] private UnitStats unitStats;
    public UnitStats Stats => unitStats;

    public int CurrentHp { get; private set; }  
    public int MaxHp => unitStats != null ? unitStats.MaxHp : unitData.MaxHp;
    public int Atk => Mathf.Max(0, (unitStats != null ? unitStats.Atk : unitData.Atk) + (Status != null ? Status.GetAtkModifier() : 0));
    public int Def => Mathf.Max(0, (unitStats != null ? unitStats.Def : unitData.Def) + (Status != null ? Status.GetDefModifier() : 0));
    public int Wis => unitStats != null ? unitStats.Wis : unitData.Wis;
    public int Spr => unitStats != null ? unitStats.Spr : unitData.Spr;
    public int Agl => Mathf.Max(0, (unitStats != null ? unitStats.Agl : unitData.Agl) + (Status != null ? Status.GetAglModifier() : 0));
    public int Luk => unitStats != null ? unitStats.Luk : unitData.Luk;

    
    public List<Vector2Int> AttackOffsets => unitData.AttackOffsets;

    public string UnitName => unitData.UnitName;
    public int MoveRange => unitData.MoveRange;

    public float MoveSpeed => unitData.MoveSpeed;
    
    public List<SkillData> Skills => unitData != null ? unitData.startingSkills : null;

    public MoveType MoveType => unitData.MoveType;
    

    public UnitStatus Status { get; private set; }


    [Header("Visual")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    public bool IsMoving { get; private set; }
    // 현재 유닛이 서 있는 타일
    public Tile CurrentTile { get; private set; }
    public bool HasMoved { get; private set; }
    public bool HasActed { get; private set; }
    public Vector2Int LastMoveDir { get; private set; }// 마지막 이동방향
    private Color baseColor;

    public event Action<Unit , Unit> OnDied;

    
    // HP 바 부분 임시
    [SerializeField] private Image hpBarFill;


    //이벤트부분
    

    public void Init(Tile startTile, UnitData data)
    {
        if(startTile == null)
        {
            Debug.Log($"{(data != null ? data.UnitName : "Unknown")} 배치 불가");
            return;
        }
        
        unitData = data;
        unitStats = new UnitStats(data);
        unitStats.OnMaxHpIncreased += (amount) => SetHp(CurrentHp + amount);
        
        CurrentTile = startTile;
        CurrentHp = MaxHp;

        startTile.occupyingUnit = this;
        Status = GetComponent<UnitStatus>();

        if(Status ==null)
        {
            Debug.Log($"{name} 프리팹에 UnitStatus가 미부착");
        }

        Vector3 targetPos = startTile.transform.position;
        transform.position = new Vector3(targetPos.x, targetPos.y, transform.position.z);

        if (hpBarFill != null)
            hpBarFill.fillAmount = (float)CurrentHp / MaxHp;
        
        //외형 적용
        SetColor(data.UnitColor);
    }

    /// <summary>
    /// 유닛을 목표 타일을 점유할 수 있는지만 따지기
    /// </summary>
    public bool CanMoveTo(Tile targetTile)
    {
        // TODO 2: 이동 가능 여부 체크
        // 1) targetTile이 null이거나, isWalkable이 false이거나, 
        //    이미 다른 유닛이 서 있다면(occupyingUnit != null) 이동 실패(return false)
        if(targetTile == null)
        {
            return false;
        }
        else if(targetTile.occupyingUnit != null)
        {
            return false;
        }
        else if(GetMoveCost(targetTile) == 99)
        {
            return false;
        }
        // 일단 다른 조건들은 무시
        
        return true; // 구현 후 지우거나 true로 변경
    }

    public void MoveTo(Tile targetTile)
    {
        if(CurrentTile != null)
        {
            CurrentTile.occupyingUnit = null;
        }
        CurrentTile = targetTile;

        targetTile.occupyingUnit = this;
        
        Vector3 targetPos = targetTile.transform.position;
        transform.position = new Vector3(targetPos.x, targetPos.y, transform.position.z);
        return;
    }

    // 이동력 계산 
    public int GetMoveCost(Tile tile)
    {
        if(MoveType == MoveType.Walk)
        {
            switch(tile.TerrainType)
            {
                case TerrainType.Plain :
                    return 1;
                case TerrainType.Forest :
                    return 2;   
                case TerrainType.Wall :
                    return 99;   
                default :
                    return 2;
            }
        }
        return 1;
    }
    


    public void MoveAlongPath(List<Tile> path)
    {
        if (path == null || path.Count == 0 || IsMoving) return;

        Tile destination = path[path.Count - 1];
        Tile prev = path.Count >= 2 ? path[path.Count - 2] : CurrentTile;
        if (prev != null)
            LastMoveDir = destination.GridPos - prev.GridPos;

        if (CurrentTile != null) CurrentTile.occupyingUnit = null;
        CurrentTile = destination;
        destination.occupyingUnit = this;

        
        StartCoroutine(MoveRoutine(path));
    }

    public void ReturnToTile(Tile originalTile)
    {   
        if (CurrentTile != null) CurrentTile.occupyingUnit = null;
        CurrentTile = originalTile;
        originalTile.occupyingUnit = this;
        transform.position = new Vector3(originalTile.transform.position.x, originalTile.transform.position.y, transform.position.z);
        LastMoveDir = Vector2Int.zero; // 추후에 다른 용도로 더 쓰게 도ㅓㅣ면 바꿔야할듯 lastmovedir
        SetHasMoved(false);
    }



    private IEnumerator MoveRoutine(List<Tile> path)
    {
        IsMoving = true;

        foreach(Tile tile in path)
        {
            Vector3 targetPos = new Vector3(tile.transform.position.x, tile.transform.position.y, transform.position.z);
            while (Vector3.Distance(transform.position, targetPos) > 0.01f)
            {
                transform.position = Vector3.MoveTowards(transform.position, targetPos, MoveSpeed * Time.deltaTime);
                yield return null;
            }
            transform.position = targetPos;
        }
        
        IsMoving = false;

        SetHasMoved(true);
    }


    public void TakeDamage(int damage, Unit attacker = null)
    {
        // TODO 5:
        // 1) CurrentHp에서 damage 차감 (0 밑으로 내려가지 않게 처리)
        // 2) 콘솔에 남은 HP 로그 출력
        // 3) CurrentHp <= 0 이면 OnDied?.Invoke(this); 로 사망 이벤트 발행
        SetHp(CurrentHp-damage);
        
        if(CurrentHp <= 0)
        {
            OnDied?.Invoke(this, attacker);
        }

    }

    public void SetHp(int hp)
    {
        CurrentHp = Mathf.Clamp(hp, 0, MaxHp);
        if (hpBarFill != null)
            hpBarFill.fillAmount = (float)CurrentHp / MaxHp;
    }



    //// 그래픽 관련
    public void SetColor(Color color)
    {
        baseColor = color;
        spriteRenderer.color = color;
    }

    public void SetHasMoved(bool moved)
    {
        HasMoved = moved;
    }
    public void SetHasActed(bool acted)
    {   
        HasActed = acted;
        if(acted == true)
        {
            HasMoved = true;
            LastMoveDir = Vector2Int.zero;
            spriteRenderer.color= Color.Lerp(baseColor, Color.black, 0.3f);
        }
        else
        {
            spriteRenderer.color= baseColor;
        }
    // 2) acted가 true면 공격 후 다시 못 움직이게 HasMoved = true; 로 막고, 색상을 어둡게 변경
    //    false면 원래 색상(baseColor)으로 복구
    }   




    //  턴 시작/종료 관련
    public event Action OnTurnStart, OnTurnEnd, OnActionEnd;

    public void NotifyTurnStart()
    {
        OnTurnStart?.Invoke(); // 일단 지금 예측력 회복은 요거로 호출이긴한데, 나중에 구조 바꾸고 event로 할만한거만(ui라든가) 구독해서 쓰기

        Status.HandleTurnStart();
    }
    public void NotifyTurnEnd()
    {
        OnTurnEnd?.Invoke();
    }
    public void NotifyActionEnd()
    {
        OnActionEnd?.Invoke();
        if(CurrentHp <=0 ) return;
        // 턴종 시 효과인데 적용순서+낮지 않은 의존성 고려해서 그냥 여기서 호출 다 해주기(순서 맞춰서)
        
        
        Status.HandleActionEnd();

    }

}
