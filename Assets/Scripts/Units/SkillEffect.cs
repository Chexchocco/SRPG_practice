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
    public int hitBonus = 0;
    public int critBonus = 0;

    private int CalculateDamage(Unit caster, Unit target)
    {
        int raw = isMagical ? (caster.Wis - target.Spr) : (caster.Atk - target.Def);
        return Mathf.Max(1, (int)(raw * powerMultiplier));
    }

    public override void Apply(Unit caster, Unit target, Tile targetTile)
    {
        if (target == null) return;
        target.TakeDamage(CalculateDamage(caster, target), caster);
    }

    public override void ModifyForecast(ref BattleForecast forecast, Unit caster, Unit target)
    {
        forecast.damage = CalculateDamage(caster, target);
        forecast.hitChance = Mathf.Clamp(80 + (caster.Agl - target.Agl) * 2 + hitBonus, 0, 100);
        forecast.critChance = Mathf.Clamp(caster.Luk - target.Luk + critBonus, 0, 100);
    }
}

[Serializable]
public class StatusApplyEffect : SkillEffect
{
    public StatusType type = StatusType.Stun;
    public int remainingTurns = 1;
    public int atkMod = 0, defMod = 0, aglMod = 0; //임시로
    public bool lockForesight = false, lockMove = false, lockSkill = false;

    [Range(1, 100)] public int applyChance = 100;

    public override void Apply(Unit caster, Unit target, Tile targetTile)
    {
        if (target == null || target.Status == null) return;

        if(BattleRNG.NextRN() <= applyChance)
        {
            target.Status.AddStatus(new StatusEffect
            {
                type = type,
                remainingTurns = remainingTurns,
                atkMod = atkMod,
                defMod = defMod,
                aglMod = aglMod,
                lockForesight =lockForesight,
                lockMove = lockMove,
                lockSkill = lockSkill
            });
        }
    }
}

[Serializable]
public class HealEffect : SkillEffect
{
    public int baseHeal = 10;
    public float wisRatio = 0.5f;

    public override void Apply(Unit caster, Unit target, Tile targetTile)
    {
        if (target == null) return;
        int finalHeal = (int)(baseHeal + (caster.Wis * wisRatio));
        target.SetHp(target.CurrentHp + finalHeal);
    }
}