using System.Collections.Generic;
using UnityEngine;

public enum StatusType
{
    Exhausted,  
    Poison,     
    Stun,
    Bind,
    Silence,
    StatBuff,
}

[System.Serializable]
public class StatusEffect
{
    public StatusType type;
    public int remainingTurns;
    public int atkMod, defMod, aglMod; //임시로
    public StatusEffect Clone() => (StatusEffect)this.MemberwiseClone();
}

public class UnitStatus : MonoBehaviour
{
    private Unit ownerUnit;
    private List<StatusEffect> activeEffects = new List<StatusEffect>();

    public bool IsForesightLocked = false;
    public bool IsMoveLocked => !HasStatus(StatusType.Stun) && !HasStatus(StatusType.Bind);
    public bool IsActLocked => !HasStatus(StatusType.Stun);
    public bool IsSkillLocked => !HasStatus(StatusType.Stun) && !HasStatus(StatusType.Silence);

    private void Awake()
    {
        TryGetComponent<Unit>(out ownerUnit);
        if(ownerUnit == null)
        {
            Debug.Log("Status 에서 Unit 캐싱 오류");
        }
    }


    public void HandleTurnStart() //턴 시작시 효과
    {
        for (int i = activeEffects.Count - 1; i >= 0; i--)
        {// 상태이상 효과 적용도 하는게 좋을듯?
            activeEffects[i].remainingTurns -= 1;
            if (activeEffects[i].remainingTurns <= 0)
            {
                activeEffects.RemoveAt(i);
            }
        }

    }

   public void HandleActionEnd() // 행동 종료시 효과
    {
        if (ownerUnit == null || ownerUnit.CurrentHp <= 0) return;

        if (HasStatus(StatusType.Poison))
        {
            int poisonDamage = Mathf.Max(1, ownerUnit.MaxHp / 10);
            ownerUnit.TakeDamage(poisonDamage);
        }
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