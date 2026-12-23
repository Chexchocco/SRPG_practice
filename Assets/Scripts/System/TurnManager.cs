using System;
using UnityEngine;
public class TurnManager : MonoBehaviour
{
    public Faction CurrentTurn { get; private set; } = Faction.Player;
    public int TurnCount { get; private set; } = 1;

    // 턴 시작/종료 시 해당 진영(Faction)을 알려주는 이벤트
    public event Action<Faction> OnTurnStarted;
    public event Action<Faction> OnTurnEnded;

    private void Start()
    {
        StartTurn();
    }

  
    
    private void StartTurn()
    {
        //턴시작
        Debug.Log("플레이어 턴");

        OnTurnStarted?.Invoke(CurrentTurn);
    }

    public void EndTurn()
    {
        // TODO 2:
        OnTurnEnded?.Invoke(CurrentTurn);
        if(CurrentTurn == Faction.Player)
        {
            CurrentTurn = Faction.Enemy;
        }
        else if(CurrentTurn == Faction.Enemy)
        {
            TurnCount++;
            CurrentTurn = Faction.Player;
        }
        
        OnTurnStarted?.Invoke(CurrentTurn);
        
    }

    public void RestoreTurnCount(int savedTurn)
    {
        TurnCount = Mathf.Max(1, savedTurn);
    }
}