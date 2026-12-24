using System.Collections.Generic;
using UnityEngine;

public enum StatusType
{
    Exhausted,  
    Poison,     
    Stun,
    StatBuff
}

[System.Serializable]
public class StatusEffect
{
    public StatusType type;
    public int remainingTurns;
    public int atkMod, defMod, aglMod; //임시로
    public bool lockForesight, lockMove, lockSkill;

    public StatusEffect Clone() => (StatusEffect)this.MemberwiseClone();
}

public class UnitStatus : MonoBehaviour
{
    private Unit ownerUnit;
    private List<StatusEffect> activeEffects = new List<StatusEffect>();

    public bool IsForesightLocked => activeEffects.Exists(effect => effect.lockForesight);
    public bool IsSkillLocked => activeEffects.Exists(effect => effect.lockSkill);

    private void Awake()
    {
        TryGetComponent<Unit>(out ownerUnit);
        if(ownerUnit == null)
        {
            Debug.Log("Status 에서 Unit 캐싱 오류");
        }
    }

    private void OnEnable()
    {
        if (ownerUnit != null) ownerUnit.OnTurnStart += HandleTurnStart;
    }

    private void OnDisable()
    {
        if (ownerUnit != null) ownerUnit.OnTurnStart -= HandleTurnStart;
    }

    public void AddStatus(StatusEffect newEffect)
    {
        foreach(StatusEffect statusEffect in activeEffects)
        {
            if(statusEffect.type == newEffect.type)
            {
                if(newEffect.remainingTurns > statusEffect.remainingTurns)
                {
                    statusEffect.remainingTurns= newEffect.remainingTurns;
                    
                }
                return;
            }
        }
        activeEffects.Add(newEffect.Clone());
        return;
    }

    public bool HasStatus(StatusType type)
    {
        
        if(activeEffects.Exists(effect => effect.type == type))
        {
            return true;
        }
        return false;
    }

    public int GetAtkModifier()
    {
        int retAtk =0;
        foreach(StatusEffect statusEffect in activeEffects)
        {
            retAtk += statusEffect.atkMod;
        }
        return retAtk;
    }

    public int GetDefModifier()
    {
        int retDef =0;
        foreach(StatusEffect statusEffect in activeEffects)
        {
            retDef += statusEffect.defMod;
        }
        return retDef;
    }

    public int GetAglModifier()
    {
        int retAgl =0;
        foreach(StatusEffect statusEffect in activeEffects)
        {
            retAgl += statusEffect.aglMod;
        }
        return retAgl;
    }

    private void HandleTurnStart()
    {
        for (int i = activeEffects.Count - 1; i >= 0; i--)
        {
            activeEffects[i].remainingTurns -= 1;
            if (activeEffects[i].remainingTurns <= 0)
            {
                activeEffects.RemoveAt(i);
            }
        }

    }

    public List<StatusEffect> GetClonedEffects()
    {
        List<StatusEffect> copy = new List<StatusEffect>();
        foreach (StatusEffect effect in activeEffects)
            copy.Add(effect.Clone());
        return copy;
    }

    public void RestoreEffects(List<StatusEffect> savedEffects)
    {//rewind 용으로 복구하는거임.
        activeEffects.Clear();
        if (savedEffects == null) return;
        foreach (StatusEffect effect in savedEffects)
            activeEffects.Add(effect.Clone());
    }

    public StatusEffect GetStatusClone(StatusType type)
    {
        StatusEffect found = activeEffects.Find(e => e.type == type);
        return found != null ? found.Clone() : null;
    }

    public void ClearAllDebuffs()
    {
        //디버프 다 제거
        activeEffects.Clear();
    }
    public void RemoveStatus(StatusType targetStatusType)
    {
        //하나 제거이긴한데 일단은 조조전처럼 한 종류의 디버프를 지정해서 제거? 같은 느낌
        activeEffects.RemoveAll(s => s.type == targetStatusType);

    }
}