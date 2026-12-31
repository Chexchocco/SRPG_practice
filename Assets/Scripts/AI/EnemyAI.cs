using System.Collections.Generic;
using UnityEngine;

// AI가 최종 결정한 행동 1개를 담는 바구니
public class AIAction
{
    public Unit actor;
    public Tile moveTile;                  // 이동할 목적지 타일 (제자리면 CurrentTile)
    public Unit targetUnit;                  // 공격할 대상 (공격 못 하면 null)
    public Tile targetTile;    //선택할 타일
    public float score;                      // 이 행동의 평가 점수
    public SkillData skill; //
    public Dictionary<Tile, Tile> cameFrom;  // 이동 경로 복원용

    public Vector2Int moveDir;
}


public static class EnemyAI
{
    public static AIAction DecideAction(Unit unit, UnitAI unitAI, GridManager gridManager, List<Unit> allUnits)
    {
        // 1. 살아있는 플레이어 유닛 목록 추리기
        AIPersonality personality = unitAI.Personality;
        if (personality == null) 
        {
            Debug.Log($"{unit.name}의 personality 없음");
            return null;
        }

        List<Unit> players = new List<Unit>();
        foreach (Unit u in allUnits)
        {
            if (u != null && u.faction == Faction.Player)
                players.Add(u);
        }
        if (players.Count == 0) 
        {
            Debug.Log($"플레이어 유닛 없다고 판정");
            return null;
        }

        // 2. 이동 가능한 타일 후보 모으기 (제자리 포함!)
        
        
        Dictionary<Tile, Tile> cameFrom = Pathfinder.GetReachableTiles(gridManager, unit.CurrentTile, unit);
        List<Tile> candidateTiles = new List<Tile> { unit.CurrentTile };
        if (personality.MovePolicy != MovePolicy.HoldPosition)
        {
            foreach (Tile t in cameFrom.Keys)
            {
                if (t != unit.CurrentTile && unit.CanMoveTo(t))
                    candidateTiles.Add(t);
            }
        }

        // 3. [공격 가능 조합] 전부 탐색해서 최고 점수 찾기
        AIAction bestAttackAction = null;
        AIAction bestMoveOnlyAction = null;

        foreach (Tile tile in candidateTiles)
        {
            float positionScore = EvaluatePositionScore(unit, tile, unitAI, players, personality);
            Vector2Int moveDir = Vector2Int.zero;
            if (tile != unit.CurrentTile && cameFrom.TryGetValue(tile, out Tile prevTile) && prevTile != null)
            {
                moveDir = tile.GridPos - prevTile.GridPos;
            }

            if (bestMoveOnlyAction == null || positionScore > bestMoveOnlyAction.score)
            {
                bestMoveOnlyAction = new AIAction
                {
                    moveTile = tile,
                    targetUnit = null,
                    score = positionScore,
                    cameFrom = cameFrom
                };
                Debug.Log("best move only action 갱신");
            }

            if (!personality.CanAttack) continue;

            foreach (Unit player in players)
            {//일반공격
                float combatScore = EvaluateCombatScore(unit, player, unitAI, tile, personality, gridManager, moveDir, out SkillData bestSkill);
                if (float.IsNegativeInfinity(combatScore)) continue;
                float totalScore = positionScore + combatScore;

                if (bestAttackAction == null || totalScore > bestAttackAction.score)
                {
                    bestAttackAction = new AIAction
                    {
                        moveTile = tile,
                        targetUnit = player,
                        score = totalScore,
                        cameFrom = cameFrom,
                        skill = bestSkill
                    };
                }
                Debug.Log("best attack only action 갱신");
            }
            
            
        }
        // 4. 이동 정책 및 최종 우선순위 결정
        // 대기 요격형(AttackRangeOnly)인데 공격할 수 있는 적이 없으면 제자리 대기
        if (personality.MovePolicy == MovePolicy.AttackRangeOnly && bestAttackAction == null)
        {
            Debug.Log("대기 요격형인데 할거 없어서 대기");
            return new AIAction
            {
                moveTile = unit.CurrentTile,
                targetUnit = null,
                score = 0f,
                cameFrom = cameFrom
            };
        }

        // 공격할 수 있는 각이 1개라도 나왔으면 그중 최고 점수 반환
        if (bestAttackAction != null && bestAttackAction.score >= bestMoveOnlyAction.score)
        {
            Debug.Log("attack only action 반환");
            return bestAttackAction;
        }

        // 
        Debug.Log("move only action 반환");
        return bestMoveOnlyAction;
  }

    private static float EvaluateCombatScore(Unit unit, Unit target, UnitAI unitAI, Tile standTile, AIPersonality p, GridManager gridManager, Vector2Int moveDir, out SkillData bestSkill)
    {
        bestSkill = null;
        float score = float.NegativeInfinity;
        Vector2Int relPos = target.CurrentTile.GridPos - standTile.GridPos;
        //Vector2Int movDir = GridPhysics.GetLastMoveDirection(unit)
        if (unit.AttackOffsets.Contains(relPos)) 
        {   
            BattleForecast forecast = CombatCalculator.Simulate(unit, target, standTile, target.CurrentTile, null, gridManager, moveDir);
            score = CalculateForecastScore(forecast, target, p);
        }
        foreach(SkillData skill in unit.Skills)
        {
            if (skill.rangeOffsets.Contains(relPos))
            {
                if (skill == null || skill.targetType != SkillTargetType.Enemy) continue;
                BattleForecast forecast = CombatCalculator.Simulate(unit, target, standTile, target.CurrentTile, skill, gridManager, moveDir);
                float newScore = CalculateForecastScore(forecast, target, p);
                if(score < newScore)
                {
                    score = newScore;
                    bestSkill = skill;
                }
            }
        }
        


        
        return score;
    }
    private static float EvaluatePositionScore(Unit unit, Tile tile, UnitAI unitAI, List<Unit> players, AIPersonality p)
    {
        float score = 0f;

        // 1. 가장 가까운 적과의 맨해튼 거리
        int minEnemyDist = int.MaxValue;
        foreach (Unit player in players)
        {
            int d = GetManhattanDistance(tile.GridPos, player.CurrentTile.GridPos);
            if (d < minEnemyDist) minEnemyDist = d;
        }
        // 접근형(+)은 거리가 작을수록 높은 점수, 도주형(-)은 거리가 클수록 높은 점수
        score -= minEnemyDist * p.EnemyDistanceWeight;

        // 2. 호위 기믹: 지정된 호위 대상이 살아있다면 그 곁을 지키도록 가산점
        if (unitAI.EscortTarget != null && unitAI.EscortTarget.CurrentHp > 0)
        {
            int escortDist = GetManhattanDistance(tile.GridPos, unitAI.EscortTarget.CurrentTile.GridPos);
            score -= escortDist * p.EscortProximityWeight;
        }

        // 3. 타이브레이커: 모든 조건이 같다면 제자리 유지를 미세하게 선호 (헛걸음 방지)
        if (tile != unit.CurrentTile)
            score -= 0.05f;

        return score;
    }

    private static int GetManhattanDistance(Vector2Int a, Vector2Int b)
    {
        return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
    }

    private static float CalculateForecastScore(BattleForecast forecast, Unit target, AIPersonality p)
    {
        float score = 0f;

        // 기본 공격 보너스 (피해량 0이어도 공격 의지가 있다면 최소 점수 부여)
        score += 10f;
        score += forecast.damage * p.DamageWeight ;

        if (forecast.defenderAfterHp == 0)
        {
            score += p.KillBonus;
        }
        else
        {
            // 절대 HP 대신 남은 체력 비율로 계산해 탱커/딜러 간 공정 비교
            float missingHpRatio = 1f - ((float)forecast.defenderAfterHp / Mathf.Max(1, target.MaxHp));
            score += missingHpRatio * p.LowHpTargetWeight;
        }

        // 반격 리스크 계산 (선공으로 처치할 수 있으면 반격 피해 없음)
        if (forecast.defenderAfterHp > 0 && forecast.canCounter)
        {
            score -= forecast.counterDamage * p.CounterRiskPenalty;

            if (forecast.attackerAfterHp == 0)
                score -= p.LethalCounterPenalty;
        }
        
        score += forecast.tacticalBonus;

        return score;
    }
}