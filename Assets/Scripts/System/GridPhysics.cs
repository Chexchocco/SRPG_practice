using System.Collections.Generic;
using UnityEngine;

public static class GridPhysics
{
    public static Vector2Int GetKnockbackDirection(Vector2Int originPos, Vector2Int targetPos, Vector2Int lastMoveDir = default)
    {
        Vector2Int diff = targetPos - originPos;
        if (diff == Vector2Int.zero) return Vector2Int.zero;

        int absX = Mathf.Abs(diff.x);
        int absY = Mathf.Abs(diff.y);

        if (absX > absY) return new Vector2Int(diff.x > 0 ? 1 : -1, 0);
        if (absY > absX) return new Vector2Int(0, diff.y > 0 ? 1 : -1);

        // 완전 대각선일 때 직전 이동 방향 우선
        if (lastMoveDir.x != 0 && Mathf.Sign(lastMoveDir.x) == Mathf.Sign(diff.x))
            return new Vector2Int(diff.x > 0 ? 1 : -1, 0);
        if (lastMoveDir.y != 0 && Mathf.Sign(lastMoveDir.y) == Mathf.Sign(diff.y))
            return new Vector2Int(0, diff.y > 0 ? 1 : -1);

        // 제자리 공격 등 기본값 그냥 x축으로 보내기
        return new Vector2Int(diff.x > 0 ? 1 : -1, 0);
    }

    public static Tile TracePushDestination(
        IBoardView gridManager, Tile startTile, Vector2Int dir, int distance,
        Unit pushedUnit, out Unit collidedUnit)
    {
        collidedUnit = null;
        Tile current = startTile;
        if (gridManager == null || startTile == null || dir == Vector2Int.zero) return current;

        for (int i = 0; i < distance; i++)
        {
            Vector2Int nextPos = current.GridPos + dir;
            Tile next = gridManager.GetTileAt(nextPos);
            if (next == null || pushedUnit.GetMoveCost(next) >= 99)
                break; // 맵 끝 또는 벽 충돌

            Unit occupant = gridManager.GetUnitAt(nextPos);
            if (occupant != null)
            {
                collidedUnit = occupant; // 실제든 가상이든 동일한 충돌 판정
                break;
            }
            current = next;
        }
        return current;
    }



    public static Vector2Int GetLastMoveDirection(Tile originTile, List<Tile> movePath)
    { // 이동 경로에 따른 방향(넉백 방향 / 캐릭터 보는 시선 등에 쓰면 될듯)
        if (movePath == null || movePath.Count == 0 || originTile == null)
            return Vector2Int.zero;

        Tile prev = movePath.Count >= 2 ? movePath[movePath.Count - 2] : originTile;
        return movePath[movePath.Count - 1].GridPos - prev.GridPos;
    }

    public static int GetStraightRunDistance(Tile originTile, List<Tile> movePath)
    { //직선 이동 거리인데 특성이나 효과 등에 쓸듯
        if (movePath == null || movePath.Count == 0 || originTile == null)
            return 0;

        Vector2Int lastDir = GetLastMoveDirection(originTile, movePath);
        if (lastDir == Vector2Int.zero) return 0;

        int straightCount = 0;
        for (int i = movePath.Count - 1; i >= 0; i--)
        {
            Tile prev = (i > 0) ? movePath[i - 1] : originTile;
            Vector2Int stepDir = movePath[i].GridPos - prev.GridPos;
            if (stepDir == lastDir) straightCount++;
            else break;
        }
        return straightCount;
    }
}