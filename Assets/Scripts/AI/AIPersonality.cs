using UnityEngine;

public enum MovePolicy
{
    Free,               // 자유 이동
    HoldPosition,       // 절대 이동 안 함 (문지기/포탑)
    AttackRangeOnly,     // 이번 턴에 때릴 수 있는 적이 있을 때만 이동 (대기 요격형)
    Move // 특정 위치로 이동
}


[CreateAssetMenu(menuName = "SRPG/AIPersonality")]
public class AIPersonality : ScriptableObject
{
    [field: SerializeField] public string PersonalityName { get; private set; }
    [field: SerializeField] public MovePolicy MovePolicy { get; private set; } = MovePolicy.Free;
    [field: SerializeField] public bool CanAttack { get; private set; } = true;

    [Header("전투 평가 가중치")]
    [field: SerializeField] public float DamageWeight { get; private set; } = 2.0f;       // 가하는 피해 선호도
    [field: SerializeField] public float KillBonus { get; private set; } = 100.0f;        // 처치 가능 보너스
    [field: SerializeField] public float LowHpTargetWeight { get; private set; } = 20.0f; // 체력 비율 낮은 적 선호도
    [field: SerializeField] public float CounterRiskPenalty { get; private set; } = 1.0f; // 반격 피해 기피도
    [field: SerializeField] public float LethalCounterPenalty { get; private set; } = 300f; // 반격으로 내가 죽을 때 감점

    [Header("위치 / 거리 가중치")]
    [Tooltip("양수(+)면 적에게 접근, 음수(-)면 적에게서 도주(카이팅)")]
    [field: SerializeField] public float EnemyDistanceWeight { get; private set; } = 1.5f;
    [Tooltip("호위 대상이 지정된 경우, 그 대상과 가까울수록 가산점")]
    [field: SerializeField] public float EscortProximityWeight { get; private set; } = 0f;
}