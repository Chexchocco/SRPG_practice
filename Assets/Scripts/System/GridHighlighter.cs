using UnityEngine;
using System.Collections.Generic;

public class GridHighlighter : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    
    [Header("References")]
    [SerializeField] private GridManager gridManager;

    private List<Tile> highlightedTiles = new List<Tile>();
    private List<Tile> attackableTiles = new List<Tile>();

    private bool isGlobalDangerOn = false;
    private HashSet<Tile> globalDangerTiles = new HashSet<Tile>();


    public Dictionary<Tile, Tile> ShowMoveRange(Unit unit)
    {
        Dictionary<Tile, Tile> currentCameFrom = new Dictionary<Tile, Tile>();
        if(unit == null)
        {
            return currentCameFrom;
        }
        
        currentCameFrom = Pathfinder.GetReachableTiles(gridManager, unit.CurrentTile, unit);
        
        bool isPlayer = unit.faction == Faction.Player;

        foreach(Tile t in currentCameFrom.Keys)
        {
            HighlightTile(t, isPlayer ? Color.skyBlue : Color.orange, isPlayer);
            
        }
        return currentCameFrom;
    }

    public void ShowAttackRange(Unit unit, List<Vector2Int> givenOffset = null)
    {
        attackableTiles.Clear();
        if(unit == null)
        {
            return;
        }
        Vector2Int center = unit.CurrentTile.GridPos;
        if(givenOffset != null)
        {
            foreach (Vector2Int offset in givenOffset)
            {
                Tile t = gridManager.GetTileAt(center + offset);
                {
                    if( t != null)
                    {
                        attackableTiles.Add(t);
                        HighlightTile(t, Color.red);
                    }
                }
            }
        }
        else
        { 
            foreach (Vector2Int offset in unit.AttackOffsets)
            {
                Tile t = gridManager.GetTileAt(center + offset);
                {
                    if( t != null)
                    {
                        attackableTiles.Add(t);
                        HighlightTile(t, Color.red);
                    }
                }
            }
        }
    }
    private HashSet<Tile> GetThreatTiles(Unit enemy, Dictionary<Tile, Tile> reachableTiles = null)
    {
        HashSet<Tile> threatTiles = new HashSet<Tile>();
        if (enemy == null) return threatTiles;
        Dictionary<Tile, Tile> tiles = reachableTiles ?? Pathfinder.GetReachableTiles(gridManager, enemy.CurrentTile, enemy);
        foreach(Tile t in tiles.Keys)
        {
            foreach(Vector2Int offset in enemy.AttackOffsets)
            {
                Tile attackTile = gridManager.GetTileAt(t.GridPos + offset);
                if(attackTile != null)
                {
                    threatTiles.Add(attackTile);
                }
            }
        }
        return threatTiles;
    }

    public void ShowEnemyThreatRange(Unit enemy)
    {
        Dictionary<Tile, Tile> currentCameFrom = new Dictionary<Tile, Tile>();
        if(enemy == null)
        {
            return;
        }
        currentCameFrom = Pathfinder.GetReachableTiles(gridManager, enemy.CurrentTile, enemy);
        HashSet<Tile> threatTiles = GetThreatTiles(enemy, currentCameFrom);
        foreach(Tile t in currentCameFrom.Keys)
        {
            HighlightTile(t, Color.orange, false);
            
        }
        threatTiles.ExceptWith(currentCameFrom.Keys);
        foreach (Tile t in threatTiles)
        {
            HighlightTile(t, Color.softRed, false);
        }
        
    }

    public void RefreshGlobalDangerZone(List<Unit> allUnits)
    {
        if (isGlobalDangerOn)
        {
            foreach (Tile t in globalDangerTiles)
            {
                t.SetDangerHighlight(false);
            }
        }
        
        globalDangerTiles.Clear();

        foreach(Unit enemy in allUnits)
        {
            if(enemy != null && enemy.faction == Faction.Enemy)
            {
                globalDangerTiles.UnionWith(GetThreatTiles(enemy));
            }
        }

        if (isGlobalDangerOn)
        {
            ApplyGlobalDangerHighlight();
        }
    }
    private void ApplyGlobalDangerHighlight()
    {
        foreach (Tile t in globalDangerTiles)
        {
            // 현재 선택/조회 하이라이트(하늘색 등)가 이미 칠해진 칸은 덮어쓰지 않음
            t.SetDangerHighlight(true);
        }
    }

    public void ToggleGlobalDangerZone()
    {
        isGlobalDangerOn = !isGlobalDangerOn;
        if(isGlobalDangerOn == true)
        {
            ApplyGlobalDangerHighlight();
        }
        else
        {
            foreach (Tile t in globalDangerTiles)
            {
                t.SetDangerHighlight(false);
            }
        }
    }

    /// // 하이라이트 켤 때는 무조건 이 함수로만 켜기
    private void HighlightTile(Tile tile, Color color, bool blendWithDanger = true)
    {
        if (tile == null) return;
        tile.SetHighlight(true, color, blendWithDanger);
        highlightedTiles.Add(tile);
    }
    public void ClearHighlight()
    {

        foreach (Tile t in highlightedTiles)
        {
            t.SetHighlight(false);
        }
        
        highlightedTiles.Clear();

    }
}
