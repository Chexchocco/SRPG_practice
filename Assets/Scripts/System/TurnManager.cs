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
        // TODO 1:
        // 게임 시작 시 현재 턴(Player) 시작을 알리는 로그 출력 및
        // OnTurnStarted 이벤트 발행 (부록 참고)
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
        // 1) 현재 턴 종료 이벤트(OnTurnEnded) 발행
        // 2) CurrentTurn을 Player ↔ Enemy로 전환
        //    (만약 다시 Player 턴으로 돌아왔다면 TurnCount 1 증가)
        // 3) 콘솔에 현재 턴 수와 누구 턴인지 로그 출력
        // 4) 새로 시작된 턴에 대해 OnTurnStarted 이벤트 발행
    }
}