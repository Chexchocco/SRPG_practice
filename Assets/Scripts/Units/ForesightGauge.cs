using System;
using UnityEngine;

public class ForesightGauge : MonoBehaviour
{
    public int BaseMax { get; private set; }  
    public int CurrentMax { get; private set; }  
    public int Current { get; private set; }  
    public int RegenPerTurn { get; private set; }  

    // TODO 2: UI 갱신용 이벤트 선언하기 (현재 수치, 현재 최대치를 전달하는 Action<int, int>)
    public event Action<int, int> RenewGauge;
    private Unit ownerUnit;
    private void NotifyChanged() => RenewGauge?.Invoke(Current, CurrentMax);
    private void Awake()
    {
        if(TryGetComponent(out Unit unit))
        {
            ownerUnit = unit;
        }
    }

    private void OnEnable()
    {
        if(ownerUnit != null)
        {
            ownerUnit.OnTurnStart += HandleTurnStart;
        }
        // TODO 4: ownerUnit이 null이 아니면 ownerUnit.OnTurnStart에 턴 시작 회복 함수를 구독(+=)하기
        // (유닛이 사망 후 되감기로 SetActive(true) 될 때도 자동 재구독되도록 OnEnable에서 처리)
    }

    private void OnDisable()
    {
        if (ownerUnit != null)
        {
            ownerUnit.OnTurnStart -= HandleTurnStart;
        }
    }

    public void Init(int max, int regen)
    {
        
        BaseMax = max;
        CurrentMax =max;
        Current = max;
        RegenPerTurn = regen;
        
        NotifyChanged();
    }

    public bool CanSpend(int cost)
    {
        if(Current >= cost)
        {
            return true;
        }
        return false;
    }

    public bool Spend(int cost)
    {
        if(CanSpend(cost))
        {
            Current -= cost;
            
            NotifyChanged();
            return true;
        }
        return false;
    }

    private void HandleTurnStart()
    {
        Current = Mathf.Clamp(Current + RegenPerTurn, 0 , CurrentMax);

        NotifyChanged();
        
    }

    public void ApplyRewindPenalty(int maxLoss, int tempDrain)
    {
        CurrentMax = Mathf.Max(0, CurrentMax - maxLoss);
        Current = Mathf.Clamp(Current - tempDrain, 0 , CurrentMax);
        NotifyChanged();
    }

    public void RestoreState(int current, int currentMax)
    {
        CurrentMax = currentMax;
        Current = Mathf.Clamp(current, 0, CurrentMax);
        NotifyChanged();
    }
}