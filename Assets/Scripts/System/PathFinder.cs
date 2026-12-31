using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

public static class Pathfinder
{
    /// <summary>
    /// 반환값: Key(도달 가능한 타일), Value(그 타일로 건너오기 직전 타일)
    /// </summary>
    public static Dictionary<Tile, Tile> GetReachableTiles(IBoardView gridManager, Tile startTile, Unit movingUnit){
        Dictionary<Tile, Tile> cameFrom = new Dictionary<Tile, Tile>();
        Dictionary<Tile, int> costSoFar = new Dictionary<Tile, int>(); //비용 기록용
        if (gridManager == null || startTile == null) return cameFrom;
        int moveRange = movingUnit.MoveRange;
        Queue<(Tile tile, int dist)> queue = new Queue<(Tile, int)>();
        

        
        queue.Enqueue( (startTile,0 ));
        costSoFar[startTile] = 0;
        cameFrom[startTile] = null;

        while(queue.Count > 0)
        {
            
            var (curTile, dist) = queue.Dequeue();

            if(dist >= moveRange)
                continue;
            if(dist > costSoFar[curTile])
                continue;
            
            List<Tile> neightbors = gridManager.GetNeighbors(curTile);
            if(curTile != startTile)
            {
                //ZOC 존 체크
                bool isInEnemyZOC = false;
                foreach(Tile t in neightbors)
                {
                    Unit occupant = gridManager.GetUnitAt(t.GridPos);
                    if (occupant != null && occupant.faction != movingUnit.faction)
                    {
                        isInEnemyZOC = true;
                        break;  
                    }
                }
                if (isInEnemyZOC) continue;
            }

            foreach(Tile t in neightbors)
            {
                int moveCost = movingUnit.GetMoveCost(t);
                int nextDist = dist + moveCost;
                Unit occupant = gridManager.GetUnitAt(t.GridPos);
                if(nextDist > moveRange)
                {
                    continue;
                }
                else if (occupant != null && occupant.faction != movingUnit.faction)
                {
                    continue;
                }

                if(!cameFrom.ContainsKey(t) || nextDist < costSoFar[t])
                {
                    cameFrom[t]= curTile;
                    costSoFar[t] = nextDist;
                    queue.Enqueue( (t, nextDist) );    
                }
                
            }


        }

        return cameFrom;
    }


    /// cameFrom 딕셔너리를 이용해 targetTile -> startTile로 거꾸로 추적 후 뒤집어서 반
    public static List<Tile> GetPath(Dictionary<Tile, Tile> cameFrom, Tile startTile, Tile targetTile)
    {
        List<Tile> path = new List<Tile>();
        if (cameFrom == null || !cameFrom.ContainsKey(targetTile)) return path;

        Tile curTile = targetTile;
        while (curTile != null && curTile != startTile)
        {
            path.Add(curTile);
            cameFrom.TryGetValue(curTile, out curTile);

        }
        path.Reverse();


        return path;
    }
}