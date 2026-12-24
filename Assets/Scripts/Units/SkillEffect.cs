using System;
using UnityEngine;

[Serializable]
public abstract class SkillEffect
{
    /// 스킬이 적중했을 때 대상(또는 타일)에게 실제 효과를 적용
    public abstract void Apply(Unit caster, Unit target, Tile targetTile);

    /// (선택) 전투 예측 UI에 스킬 수치를 반영할 때 오버라이드
    public virtual void ModifyForecast(ref BattleForecast forecast, Unit caster, Unit target) { }
}

[Serializable]
public class DamageEffect : SkillEffect
{
    public float powerMultiplier = 1.5f;
    public bool isMagical = false;
    [Min(1)] public int hitCount = 1; // 디폴트 1타

    public int CalculateSingleHitDamage(Unit caster, Unit target)
    {
        int raw = isMagical ? (caster.Wis - target.Spr) : (caster.Atk - target.Def);
        return Mathf.Max(1, (int)(raw * powerMultiplier));
    }

    public override void Apply(Unit caster, Unit target, Tile targetTile)
    {
        if (target == null) return;
        target.TakeDamage(  CalculateSingleHitDamage(caster, target) * hitCount  , caster);
    }

    public override void ModifyForecast(ref BattleForecast forecast, Unit caster, Unit target)
    {
        forecast.damage += CalculateSingleHitDamage(caster, target) * hitCount;
    }
}

[Serializable]
public class StatusApplyEffect : SkillEffect
{
    public StatusEffect status; // UnitStatus.cs에 정의된 상태이상/버프 구조체 (타입, 지속턴, 수치 포함)
    [Range(1, 100)] public int applyChance = 100;
    public int remainingTurns = 1;
    public bool lockForesight = false, lockMove = false, lockSkill = false;

    public override void Apply(Unit caster, Unit target, Tile targetTile)
    {
        if (target == null || target.Status == null) return;

        if (BattleRNG.NextRN() <= applyChance)
        {
            target.Status.AddStatus(status);
        }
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

    public override void Apply(Unit caster, Unit target, Tile targetTile)
    {
        if (target == null) return;
        int healAmount = CalculateHeal(caster);
        target.SetHp(target.CurrentHp + healAmount);
    }
}

[Serializable]
public class CleanseEffect : SkillEffect
{
    public bool removeAll = false;
    public StatusType targetStatusType; // removeAll이 false일 때 특정 상태이상만 해제

    public override void Apply(Unit caster, Unit target, Tile targetTile)
    {
        if (target == null || target.Status == null) return;

        if (removeAll)
            target.Status.ClearAllDebuffs(); // UnitStatus에 만든 전체 해제 메서드 호출
        else
            target.Status.RemoveStatus(targetStatusType);
    }
}