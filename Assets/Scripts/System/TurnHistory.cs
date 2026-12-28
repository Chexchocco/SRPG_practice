using System.Collections.Generic;
using UnityEngine;

public struct UnitSnapshot //유닛 정보 저장
{
    public Unit unit;
    public Vector2Int gridPos;
    public int currentHp;
    public bool hasActed;
    public bool isAlive;
    public UnitStats.Snapshot statSnapshot;
    public List<StatusEffect> statuses;
}

public class TurnSnapshot
{
    public string description; // UI 표시용 
    public int turnNumber;
    public int rngCursor;
    public int foresightPoint;
    public List<UnitSnapshot> units = new List<UnitSnapshot>();
}
public class TurnHistory
{
    private List<TurnSnapshot> snapshots = new List<TurnSnapshot>();
    public IReadOnlyList<TurnSnapshot> Snapshots => snapshots;
    public bool CanUndo => snapshots.Count > 1;
    
    public TurnSnapshot Peek(int targetIndex)
    {
        if (targetIndex < 0 || targetIndex >= snapshots.Count - 1) return null;
        return snapshots[targetIndex];
    }
    public void SaveSnapshot(
        List<Unit> allUnits, int rngCursor, int foresight, 
        int turnCount,
        Unit actingUnit, Tile originTile, string desc = "")
    {
        TurnSnapshot snap = new TurnSnapshot
        {
            description = desc,
            turnNumber= turnCount,
            rngCursor = rngCursor,
            foresightPoint = foresight
        };

        foreach (Unit u in allUnits)
        {
            if (u == null) continue;

            Vector2Int pos = (u == actingUnit && originTile != null) ? originTile.GridPos : u.CurrentTile.GridPos;
            bool acted = (u == actingUnit) ? false : u.HasActed;

            snap.units.Add(new UnitSnapshot
            {
                unit = u,
                gridPos = pos,
                currentHp = u.CurrentHp,
                hasActed = acted,
                statSnapshot = u.Stats.CreateSnapshot(),
                isAlive = u.gameObject.activeSelf,
                statuses = u.Status != null ? u.Status.GetClonedEffects() : null
            });
        }

        snapshots.Add(snap);
    }

    public TurnSnapshot RewindTo(int targetIndex)
    {
        if (targetIndex < 0 || targetIndex >= snapshots.Count - 1) return null;

        TurnSnapshot target = snapshots[targetIndex];
        snapshots.RemoveRange(targetIndex + 1, snapshots.Count - (targetIndex + 1));
        return target;
    }

    public void Clear() => snapshots.Clear();
}