using System.Collections.Generic;
using UnityEngine;

public enum SkillTargetType
{
    Enemy,  // 적 대상 (공격, 디버프)
    Ally,   // 아군 대상 (회복, 버프)
    Self,   // 시전자 자신
    Tile    // 빈 타일 포함 지형 대상 (이동, 설치기 등)
}

[CreateAssetMenu(fileName = "NewSkill", menuName = "SRPG/Skill Data")]
public class SkillData : ScriptableObject
{
    [Header("Basic Info")]
    public string skillName;
    [TextArea] public string description;
    public int cooldown = 0; // 또는 소모 코스트

    [Header("Targeting & Range")]
    public SkillTargetType targetType = SkillTargetType.Enemy;
    public List<Vector2Int> rangeOffsets = new List<Vector2Int> { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
    public List<Vector2Int> areaOffsets = new List<Vector2Int> { Vector2Int.zero }; // 단일기는 (0,0)만 유지
   
    [Header("Combat Modifiers")]
    public int hitBonus = 0;
    public int critBonus = 0;
    public bool canBeCountered = false;

    [Header("Effects")]
    [SerializeReference]
    public List<SkillEffect> effects = new List<SkillEffect>();

    /// <summary>
    /// 중심 타일(centerTile) 기준으로 areaOffsets를 적용한 실제 피격 타일 목록 반환
    /// </summary>
    public List<Tile> GetAffectedTiles(Tile centerTile, GridManager gridManager)
    {
        List<Tile> result = new List<Tile>();
        if (centerTile == null || gridManager == null) return result;
        Vector2Int centerPos = centerTile.GridPos;
        foreach(Vector2Int area in areaOffsets)
        {
            Tile areaTile = gridManager.GetTileAt(centerPos+area);
            if(areaTile != null)
            {
                result.Add(areaTile);
            }
        }

        return result;
    }

    //임시 인스펙터용 
    [ContextMenu("Effects/Add Damage Effect")]
    private void AddDamageEffect() => effects.Add(new DamageEffect());

    [ContextMenu("Effects/Add Status Effect")]
    private void AddStatusEffect() => effects.Add(new StatusApplyEffect());

    [ContextMenu("Effects/Add Heal Effect")]
    private void AddHealEffect() => effects.Add(new HealEffect());
    [ContextMenu("Effects/Add Cleanse Effect")]
    private void AddCleanseEffect() => effects.Add(new CleanseEffect());
    [ContextMenu("Effects/Add Knockback Effect")]
    private void AddKnockbackEffect() => effects.Add(new KnockbackEffect());
}