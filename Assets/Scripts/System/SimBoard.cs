using UnityEngine;
using System.Collections.Generic;

public struct SimUnit
{
    public Unit unit; //없긴함 아직
    public Vector2Int pos;
    public int hp;
    public bool hasActed;
}

public class SimBoard : IBoardView
{
    private readonly GridManager _gridManager; // 원본 맵 참조만 
    private readonly SimUnit[] _units;      // 가상 유닛 정보

    public SimBoard(GridManager gridManager, List<Unit> allUnits)
    {
        _gridManager = gridManager;
        _units = new SimUnit[allUnits.Count];

        for (int i = 0; i < allUnits.Count; i++)
        {
            Unit u = allUnits[i];
            _units[i] = new SimUnit
            {
                unit = u,
                pos = u.CurrentTile != null ? u.CurrentTile.GridPos : Vector2Int.zero,
                hp = u.CurrentHp,
                hasActed = false
            };
        }
    }
    private SimBoard(GridManager gridManager, SimUnit[] clonedUnits)
    {
        _gridManager = gridManager;
        _units = clonedUnits;
    }

    public SimBoard Clone()
    {
        SimUnit[] copy = new SimUnit[_units.Length];
        System.Array.Copy(_units, copy, _units.Length);
        return new SimBoard(_gridManager, copy);
    }

    public Tile GetTileAt(Vector2Int pos) => _gridManager.GetTileAt(pos);
    public List<Tile> GetNeighbors(Tile tile) => _gridManager.GetNeighbors(tile);

    //  바뀌는 유닛 정보만 오버라이드
    public Unit GetUnitAt(Vector2Int pos)
    {
        for (int i = 0; i < _units.Length; i++)
        {
            if (_units[i].hp > 0 && _units[i].pos == pos)
                return _units[i].unit;
        }
        return null;
    }
    public Vector2Int GetPos(Unit unit)
    {
        int idx = FindIndex(unit);
        return idx >= 0 ? _units[idx].pos : Vector2Int.zero;
    }

    public int GetHp(Unit unit)
    {
        int idx = FindIndex(unit);
        return idx >= 0 ? _units[idx].hp : 0;
    }

    //AI 시뮬레이션 전용 가상 상태 변경
    public void MoveUnit(Unit unit, Vector2Int newPos)
    {
        int idx = FindIndex(unit);
        if (idx >= 0) _units[idx].pos = newPos;
    }

    public void ApplyDamage(Unit target, int damage)
    {
        int idx = FindIndex(target);
        if (idx >= 0) _units[idx].hp = Mathf.Max(0, _units[idx].hp - damage);
    }

    public void MarkActed(Unit unit)
    {
        int idx = FindIndex(unit);
        if (idx >= 0) _units[idx].hasActed = true;
    }

    private int FindIndex(Unit unit)
    {
        for (int i = 0; i < _units.Length; i++)
        {
            if (_units[i].unit == unit) return i;
        }
        return -1;
    }
    public bool IsActed(Unit unit)
    {
        int idx = FindIndex(unit);
        if (idx >= 0 && _units[idx].hasActed == true) return true;
        return false;
    }
}