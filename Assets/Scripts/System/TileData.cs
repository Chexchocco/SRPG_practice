using UnityEngine;

public enum TerrainType
{
    Plain, // 평지
    Forest, // 숲
    Hill, // 언덕
    Mountain, //산
    Wall, // 벽
    Water, // 물
    Air // 허공
}

[CreateAssetMenu(fileName = "TileData", menuName = "Scriptable Objects/TileData")]
public class TileData : ScriptableObject
{
    [field: SerializeField] public string TileName { get; private set; }
    [field: SerializeField] public TerrainType TerrainType { get; private set; }
    [field: SerializeField] public Color TerrainColor {get; private set;}

    [Header("이동력")]
    public int walkCost = 1;
    public int rideCost = 1;
    public int flyCost = 1;
    
    [Header("전투 및 턴 보정")]
    public int defBonus = 0;        // 방어 보너스
    public int sprBonus = 0;        // 마법 방어 보너스
    [Range(0f, 1f)]
    public float turnStartHealRatio = 0f; // 턴 시작 시 최대 체력 비례 회복 


    public int GetMoveCost(MoveType moveType)
{
    return moveType switch
    {
        MoveType.Walk => walkCost,
        MoveType.Ride => rideCost,
        MoveType.Fly => flyCost,
        MoveType.Phase => 1,
        _ => walkCost
    };
}
}
