using UnityEngine;
using System;
using UnityEngine.UI;
using System.Collections; 
using System.Collections.Generic;
using UnityEngine.InputSystem;


public enum Faction { Player, Enemy}
public class Unit : MonoBehaviour
{

    [Header("Unit Info")]
    public Faction faction = Faction.Player;

    [SerializeField] private UnitData unitData;
    [SerializeField] private AIPersonality aIPersonality;


    public int CurrentHp { get; private set; }  


    /// <summary>
    /// </summary>
    //
    public AIPersonality Personality => aIPersonality;
    public int AttackPower => unitData.AttackPower;
    public int AttackRange => unitData.AttackRange; 
    public List<Vector2Int> AttackOffsets => unitData.AttackOffsets;

    public string UnitName => unitData.UnitName;
    public int MoveRange => unitData.MoveRange;

    public int MaxHp =>unitData.MaxHp;
    public float MoveSpeed => unitData.MoveSpeed;
    public int Atk => unitData.Atk;
    public int Def => unitData.Def;
    public int Wis => unitData.Wis;
    public int Spr => unitData.Spr;
    public int Agl => unitData.Agl;
    public int Luk => unitData.Luk;


    public MoveType MoveType => unitData.MoveType;
    

    [Header("Visual")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    public bool IsMoving { get; private set; }
    // 현재 유닛이 서 있는 타일
    public Tile CurrentTile { get; private set; }
    public bool HasMoved { get; private set; }
    public bool HasActed { get; private set; }
    private Color baseColor;

    public event Action<Unit> OnDied;

    
    // HP 바 부분 임시
    [SerializeField] private Image hpBarFill;

    /// <summary>
    /// 1. 유닛을 특정 타일에 처음 배치할 때 호출
    /// </summary>
    public void Init(Tile startTile, UnitData data)
    {
        if(startTile == null)
        {
            Debug.Log($"{UnitName} 배치 불가");
            return;
        }
        unitData = data;
        CurrentTile = startTile;
        CurrentHp = MaxHp;

        startTile.occupyingUnit = this;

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

        // 1) 논리적 데이터(타일 점유)는 출발할 때 미리 목적지로 갱신해 두면 꼬이지 않음
        Tile destination = path[path.Count - 1];
        if (CurrentTile != null) CurrentTile.occupyingUnit = null;
        CurrentTile = destination;
        destination.occupyingUnit = this;

        // 2) 시각적 이동(코루틴) 시작
        StartCoroutine(MoveRoutine(path));
    }

    public void ReturnToTile(Tile originalTile)
    {
        CurrentTile.occupyingUnit = null;
        CurrentTile = originalTile;
        originalTile.occupyingUnit = this;
        transform.position = new Vector3(originalTile.transform.position.x, originalTile.transform.position.y, transform.position.z);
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

    public void Attack(Unit target)
    {
        if(target == null)
        {
            return;
        }
        Debug.Log($"{UnitName}이 {target.UnitName} 공격해 {AttackPower}만큼 피해입힘");
        target.TakeDamage(AttackPower);
        SetHasActed(true);
        // TODO 4:
        // 1) target이 null이면 return
        // 2) 콘솔에 공격 로그 출력 (누가 누구에게 몇 데미지)
        // 3) target.TakeDamage(attackPower) 호출
        // 4) 공격했으므로 SetHasActed(true) 호출
    }

    public void TakeDamage(int damage)
    {
        // TODO 5:
        // 1) CurrentHp에서 damage 차감 (0 밑으로 내려가지 않게 처리)
        // 2) 콘솔에 남은 HP 로그 출력
        // 3) CurrentHp <= 0 이면 OnDied?.Invoke(this); 로 사망 이벤트 발행
        CurrentHp = Mathf.Max(0, CurrentHp - damage);
        
        if (hpBarFill != null)
            hpBarFill.fillAmount = (float)CurrentHp / MaxHp;
        
        if(CurrentHp <= 0)
        {
            OnDied?.Invoke(this);
        }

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
            spriteRenderer.color= Color.Lerp(baseColor, Color.black, 0.3f);
        }
        else
        {
            spriteRenderer.color= baseColor;
        }
    // 2) acted가 true면 공격 후 다시 못 움직이게 HasMoved = true; 로 막고, 색상을 어둡게 변경
    //    false면 원래 색상(baseColor)으로 복구
    }   


}