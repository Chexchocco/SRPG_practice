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
}
