using System.Collections.Generic;
using UnityEngine;


public enum MoveType
{
    Walk,            // 걷기
    Ride,   // 말 등 탑승
    Fly,          //  날라다니기
    Phase // 통과형
      
}

public enum ElementType
{
    None,   // 무속성 (일반 병졸, 야수 등)
    Wood,   // 목
    Fire,   // 화
    Earth,  // 토
    Metal,  // 금
    Water   // 수
}

[CreateAssetMenu(fileName = "UnitData", menuName = "SRPG/UnitData")]
public class UnitData : ScriptableObject
{
    [field: SerializeField] public string UnitName { get; private set; }
    [field: SerializeField] public ElementType Element { get; private set; } = ElementType.None;
    //[field: SerializeField] public AIPersonality AIPersonality { get; private set; }
    
    [Header("기본 전투 스탯")]
    [field: SerializeField] public int AttackPower { get; private set; } = 40;
    [field: SerializeField] public int AttackRange { get; private set; } = 1;
    [field: SerializeField] public int MoveRange { get; private set; } = 5;
    [field: SerializeField] public float MoveSpeed { get; private set; } = 5f;
    [field: SerializeField] public MoveType MoveType { get; private set; } = MoveType.Walk;

    [Header("기본 스탯")]
    [field: SerializeField] public int MaxHp { get; private set; } = 80;
    [field: SerializeField] public int Atk { get; private set; } = 15;  // 무력 (물리 공격)
    [field: SerializeField] public int Def { get; private set; } = 8;     // 수비 (물리 방어)
    [field: SerializeField] public int Wis { get; private set; } = 10;  // 지력 (술법 공격)
    [field: SerializeField] public int Spr { get; private set; } = 8;    // 영력 (속성 수치 & 비약점 마방)
    [field: SerializeField] public int Agl { get; private set; } = 10;  // 민첩 (명중/회피)
    [field: SerializeField] public int Luk { get; private set; } = 5;      // 운 (치명/저항)


    [Header("고정성장치")]
    public int hpGrowth = 4;
    public int atkGrowth = 2;
    public int defGrowth = 1;
    public int wisGrowth = 1;
    public int sprGrowth = 1;
    public int aglGrowth = 2;
    public int lukGrowth = 1;

    [Header("난수테이블")]
    [SerializeField] private int[] statRnTable;
    public int[] StatRnTable => statRnTable;

    [Header("스킬관련")]
    public List<SkillData> startingSkills;

    [Header("공격 가능 상대 좌표")]
    [field: SerializeField] public List<Vector2Int> AttackOffsets { get; private set; } = new()
    {
        Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right
    };


    [Header("Visual (프로토타입용 색상 -> 추후 스프라이트 교체)")]
    [field: SerializeField] public Color UnitColor { get; private set; } = Color.white;


    [Header("판정용")]
    [field: SerializeField] public bool isProtagonist { get; private set; } = false;
    [field: SerializeField] public int baseMaxForesight { get; private set; } = 100;
    [field: SerializeField] public int foresightRegen { get; private set; } = 10;


    private void OnValidate()
    {
        // 에셋 생성 시 테이블이 비어 있으면 자동으로 100개 생성해 에셋에 저장
        if (statRnTable == null || statRnTable.Length == 0)
        {
            RegenerateRnTable();
        }
    }


    [ContextMenu("Regenerate RN Table")]
    public void RegenerateRnTable()
    {
        statRnTable = new int[100];
        for (int i = 0; i < statRnTable.Length; i++)
        {
            statRnTable[i] = UnityEngine.Random.Range(0, 100);
        }
    }


    #if UNITY_EDITOR
    [ContextMenu("사거리 자동 채우기: 근접 1칸")]
    private void FillMeleeOffsets()
    {
        AttackOffsets = new List<Vector2Int>
        {
            Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right
        };
        UnityEditor.EditorUtility.SetDirty(this);
    }

    [ContextMenu("사거리 자동 채우기: 궁수 2칸 (도넛형)")]
    private void FillArcherOffsets()
    {
        AttackOffsets.Clear();
        for (int dx = -2; dx <= 2; dx++)
        {
            for (int dy = -2; dy <= 2; dy++)
            {
                if (Mathf.Abs(dx) + Mathf.Abs(dy) == 2)
                    AttackOffsets.Add(new Vector2Int(dx, dy));
            }
        }
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif
}


