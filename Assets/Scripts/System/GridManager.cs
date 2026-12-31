using System.Collections.Generic;
using UnityEngine;


public interface IBoardView
{
    Tile GetTileAt(Vector2Int pos);
    List<Tile> GetNeighbors(Tile tile);
    Unit GetUnitAt(Vector2Int pos);
    Vector2Int GetPos(Unit unit);
    int GetHp(Unit unit);
}

public class GridManager : MonoBehaviour, IBoardView
{
    public Unit GetUnitAt(Vector2Int pos) => GetTileAt(pos)?.occupyingUnit;
    public Vector2Int GetPos(Unit unit) => unit.CurrentTile.GridPos;
    public int GetHp(Unit unit) => unit.CurrentHp;
    
    [Header("Grid Settings")]
    [SerializeField] private int width = 10;
    [SerializeField] private int height = 10;
    [SerializeField] private Tile tilePrefab;

    
    public int Width => width;
    public int Height => height;

    private Dictionary<Vector2Int, Tile> tiles = new Dictionary<Vector2Int, Tile>();
    [Header("Test Obstacles")]
    [SerializeField] private List<Vector2Int> wallPositions = new List<Vector2Int>
    {
        new Vector2Int(4, 5),
        new Vector2Int(5, 6),
        new Vector2Int(6, 5)
    };
    private static readonly Vector2Int[] Directions =
    {
        Vector2Int.up,
        Vector2Int.down,
        Vector2Int.left,
        Vector2Int.right
    };

    [SerializeField] private TileData plainTileData;
    [SerializeField] private TileData forestTileData;
    [SerializeField] private TileData wallTileData;




    private void Awake()
    {
        GenerateGrid();
        CenterCamera();
    }

    private void GenerateGrid()
    {
        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                Vector2Int gridPos = new Vector2Int(x, y);
                Vector3 worldPos = GridToWorld(gridPos);

                Tile spawnedTile = Instantiate(tilePrefab, worldPos, Quaternion.identity, transform);
                
                // 임시
                int randomIndex = UnityEngine.Random.Range(0, 4);
                if(randomIndex >= 2)
                {
                    spawnedTile.Init(gridPos, plainTileData);    
                }
                else if(randomIndex == 1)
                {
                    spawnedTile.Init(gridPos, forestTileData);    
                }
                else
                {
                    spawnedTile.Init(gridPos, forestTileData);    
                }

                tiles[gridPos] = spawnedTile;
            }
        }
    }

    // 카메라를 그리드 정중앙으로 이동
    private void CenterCamera()
    {
        if (Camera.main == null) return;

        float centerX = (width - 1) / 2f;
        float centerY = (height - 1) / 2f;
        Camera.main.transform.position = new Vector3(centerX, centerY, -10f);
    }

    // 그리드 좌표 -> 유니티 월드 좌표
    public Vector3 GridToWorld(Vector2Int gridPos)
    {
        return new Vector3(gridPos.x, gridPos.y, 0f);
    }

    // 유니티 월드 좌표 -> 그리드 좌표
    public Vector2Int WorldToGrid(Vector3 worldPos)
    {
        return new Vector2Int(Mathf.RoundToInt(worldPos.x), Mathf.RoundToInt(worldPos.y));
    }

    // 좌표로 타일 가져오기 (맵 밖이면 null 반환)
    public Tile GetTileAt(Vector2Int gridPos)
    {
        tiles.TryGetValue(gridPos, out Tile tile);
        return tile;
    }


    //인접 타읿 반환
    public List<Tile> GetNeighbors(Tile tile)
    {
        List<Tile> neighbors = new List<Tile>();

        if(tile == null)
            return neighbors;

        foreach(Vector2Int dir in Directions)
        {
            Tile neightborTile = GetTileAt(tile.GridPos + dir);

            if(neightborTile != null)
            {
                neighbors.Add(neightborTile);
            }

        }
        // TODO 2:
        // 1) tile이 null이면 빈 리스트 그대로 return
        // 2) Directions 배열을 foreach로 순회하면서
        //    tile.GridPos + dir 좌표의 타일을 GetTileAt()으로 조회
        // 3) 조회된 타일이 null이 아니라면 neighbors 리스트에 추가

        return neighbors;
    }

    
}