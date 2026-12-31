using System;
using UnityEngine;

[Serializable]
public abstract class SkillEffect
{
    /// 스킬이 적중했을 때 대상(또는 타일)에게 실제 효과를 적용
        public abstract void Apply(Unit caster, Unit target, Tile targetTile, IBoardView gridManager = null);

    /// (선택) 전투 예측 UI에 스킬 수치를 반영할 때 오버라이드
    public virtual void ModifyForecast(ref BattleForecast forecast, Unit caster, Unit target, IBoardView gridManager = null , Vector2Int moveDir = default) { }
}

[Serializable]
public class DamageEffect : SkillEffect
{
    public float powerMultiplier = 1.5f;
    public bool isMagical = false;
    [Min(1)] public int hitCount = 1; // 디폴트 1타

    public int CalculateDamageEffect(Unit caster, Unit target)
    {
        return CombatCalculator.CalculateDamage(caster, target, powerMultiplier, isMagical);
    }

    public override void Apply(Unit caster, Unit target, Tile targetTile, IBoardView gridManager = null)
    {
        if (target == null) return;
        target.TakeDamage(  CombatCalculator.CalculateDamage(caster, target, powerMultiplier, isMagical) );
    }

    public override void ModifyForecast(ref BattleForecast forecast, Unit caster, Unit target, IBoardView gridManager = null , Vector2Int moveDir = default)
    {
        if (target == null || target.Status == null) return;
        Tile defTile = (gridManager != null)
            ? gridManager.GetTileAt(gridManager.GetPos(target))
            : target.CurrentTile;
        int damage = CombatCalculator.CalculateDamage(caster, target, powerMultiplier, isMagical, defTile);
        forecast.damage += damage;
        forecast.defenderAfterHp = Mathf.Max(0, forecast.defenderAfterHp - damage); // 누적 안 되게 따로 해주자
    }
}

[Serializable]
public class StatusApplyEffect : SkillEffect
{
    public StatusEffect status; // UnitStatus.cs에 정의된 상태이상/버프 구조체 (타입, 지속턴, 수치 포함)
    [Range(1, 100)] public int applyChance = 100;
    public override void Apply(Unit caster, Unit target, Tile targetTile, IBoardView gridManager = null)
    {
        if (target == null || target.Status == null) return;

        if (BattleRNG.NextRN() <= applyChance)
        {
            target.Status.AddStatus(status);
        }
    }

    public override void ModifyForecast(ref BattleForecast forecast, Unit caster, Unit target, IBoardView gridManager = null , Vector2Int moveDir = default)
    {
        if (target == null || target.Status == null) return;
        if(!target.Status.HasStatus(status.type))
        {
            forecast.tacticalBonus += 3.0f; // 상태이상 중복이 아닐 시 
        }
        // 추후엔 갱신 시키는거도 고려?
        
    }
}

[Serializable]
public class HealEffect : SkillEffect
{
    public int baseHeal = 10;
    public float wisRatio = 0.5f;

    // foreacst 는 damage 만 하고, heal은 아래 함수로 해서 ui나 호버 등에 쓰기 simulate 건너뛰기
    public int CalculateHeal(Unit caster)
    {
        return Mathf.Max(1, baseHeal + Mathf.RoundToInt(caster.Wis * wisRatio));
    }

    public override void Apply(Unit caster, Unit target, Tile targetTile, IBoardView gridManager = null)
    {
        if (target == null) return;
        int healAmount = CalculateHeal(caster);
        target.SetHp(target.CurrentHp + healAmount);
    }

    public override void ModifyForecast(ref BattleForecast forecast, Unit caster, Unit target, IBoardView gridManager = null , Vector2Int moveDir = default)
    {
        if (target == null || target.Status == null) return;
        int healAmount = CalculateHeal(caster);
        forecast.defenderAfterHp = Mathf.Min(target.Stats.MaxHp, forecast.defenderAfterHp + healAmount); 
        int netHeal = forecast.defenderAfterHp - target.CurrentHp;
        // 추후엔 추가적인 평가? 이런거 넣기
        forecast.tacticalBonus += netHeal;
    }
}

[Serializable]
public class CleanseEffect : SkillEffect
{
    public bool removeAll = false;
    public StatusType targetStatusType; // removeAll이 false일 때 특정 상태이상만 해제

    public override void Apply(Unit caster, Unit target, Tile targetTile, IBoardView gridManager = null)
    {
        if (target == null || target.Status == null) return;

        if (removeAll)
            target.Status.ClearAllDebuffs(); // UnitStatus에 만든 전체 해제 메서드 호출
        else
            target.Status.RemoveStatus(targetStatusType);
    }
    public override void ModifyForecast(ref BattleForecast forecast, Unit caster, Unit target, IBoardView gridManager = null , Vector2Int moveDir = default)
    {
        if (target == null || target.Status == null) return;
        if(target.Status.HasStatus(targetStatusType))
        {
            forecast.tacticalBonus += 3.0f;
            //일단 있는거만 제거, 만약 다 제거하는거면, 일단 현재는 stat buff도 effect에 추가되어있으니 그거 감안해서
            //부정적인거만 걸러내는 함수를 만들고 더 만드는게 나을듯
        }
    }
}

[Serializable]
public class KnockbackEffect : SkillEffect
{
    [Min(1)] public int pushDistance = 1;
    public int collisionDamage = 50; 
    public override void Apply(Unit caster, Unit target, Tile targetTile, IBoardView gridManager = null)
    {
        if (target == null || target.Status == null) return;
        
        Vector2Int originPos = (targetTile != null && targetTile != target.CurrentTile)
            ? targetTile.GridPos
            : caster.CurrentTile.GridPos;

        Vector2Int dir = GridPhysics.GetKnockbackDirection(originPos, target.CurrentTile.GridPos, caster.LastMoveDir);
        if (dir == Vector2Int.zero) return;

        Tile startTile = target.CurrentTile;
        Tile destTile = GridPhysics.TracePushDestination(gridManager, startTile, dir, pushDistance, target, out Unit collidedUnit);

        int movedSteps = Mathf.Abs(destTile.GridPos.x - startTile.GridPos.x) + Mathf.Abs(destTile.GridPos.y - startTile.GridPos.y);
        bool hitObstacle = movedSteps < pushDistance;

        if (destTile != startTile)
        {
            target.MoveTo(destTile);
        }

        if (hitObstacle && collisionDamage > 0)
        {
            target.TakeDamage(collisionDamage, caster);

            if (collidedUnit != null && collidedUnit.CurrentHp > 0)
            {
                collidedUnit.TakeDamage(collisionDamage, caster);
            }
        }
    }

    public override void ModifyForecast(ref BattleForecast forecast, Unit caster, Unit target, IBoardView gridManager = null, Vector2Int moveDir = default)
    {
        if (target == null || target.Status == null) return;

        
        Vector2Int originPos = (forecast.atkTile != null) ? forecast.atkTile.GridPos : caster.CurrentTile.GridPos;
        Vector2Int effectiveMoveDir = (moveDir != Vector2Int.zero) ? moveDir : caster.LastMoveDir;

        Vector2Int dir = GridPhysics.GetKnockbackDirection(originPos, target.CurrentTile.GridPos, effectiveMoveDir);
        if (dir == Vector2Int.zero) return;
        
        Tile startTile = gridManager != null ? gridManager.GetTileAt(gridManager.GetPos(target)) : target.CurrentTile;
        Tile destTile = GridPhysics.TracePushDestination(gridManager, startTile, dir, pushDistance, target, out Unit collidedUnit);
        
        int movedSteps = Mathf.Abs(destTile.GridPos.x - startTile.GridPos.x) + Mathf.Abs(destTile.GridPos.y - startTile.GridPos.y);
        bool hitObstacle = movedSteps < pushDistance;

        if (destTile != startTile)
        {
            forecast.knockbackDestTile = destTile;

        }

        if (hitObstacle && collisionDamage > 0)
        {
            forecast.damage += collisionDamage;
            forecast.defenderAfterHp = Mathf.Max(0, forecast.defenderAfterHp - collisionDamage);
            if(collidedUnit != null)
            {
                forecast.tacticalBonus += 300f;
                forecast.collidedUnit = collidedUnit;
            }
        }

    }
}