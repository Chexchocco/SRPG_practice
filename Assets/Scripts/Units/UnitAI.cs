using UnityEngine;
using UnityEngine.Rendering;

public class UnitAI : MonoBehaviour
{
    [field: SerializeField] public AIPersonality Personality { get; private set; }

    [Header("특수 목표 (선택 사항)")]
    [field: SerializeField] public Unit EscortTarget { get; set; }    // 호위 대상
    [field: SerializeField] public Unit PriorityTarget { get; set; }  // 최우선 공격 대상

    // 런타임에 성향 교체
    public void SetPersonality(AIPersonality next)
    {
        Personality = next;
    }

    public void Init(AIPersonality personality)
    {
        Personality = personality;
    }
}