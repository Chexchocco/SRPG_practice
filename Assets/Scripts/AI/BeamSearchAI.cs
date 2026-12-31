using UnityEngine;
using System.Collections.Generic;
using System.Linq;
public class BeamNode
{
    public SimBoard board;
    public List<AIAction> actions;
    public float totalScore;

    public BeamNode(SimBoard board, List<AIAction> actions, float totalScore)
    {
        this.board = board;
        this.actions = actions;
        this.totalScore = totalScore;
    }
}
public static class BeamSearchAI
{
    public static List<AIAction> BuildTurnPlan(
        GridManager gridManager,
        List<Unit> allUnits,
        Faction aiFaction,
        int beamWidth = 4)
    {
        int aiUnitCount = allUnits.Count(u => u != null && u.faction == aiFaction && u.CurrentHp > 0);
        if (aiUnitCount == 0) return new List<AIAction>();

        SimBoard rootBoard = new SimBoard(gridManager, allUnits);
        List<BeamNode> currentBeam = new List<BeamNode>
        {
            new BeamNode(rootBoard, new List<AIAction>(), 0f)
        };

        for (int depth = 0; depth < aiUnitCount; depth++)
        {
            List<BeamNode> nextCandidates = new List<BeamNode>();

            foreach (BeamNode node in currentBeam)
            {
                List<Unit> unactedUnits = GetUnactedAIUnits(node.board, allUnits, aiFaction);
                if (unactedUnits.Count == 0)
                {
                    nextCandidates.Add(node);
                    continue;
                }

                foreach (Unit actor in unactedUnits)
                {
                    List<AIAction> unitActions = GenerateUnitActions(node.board, actor, allUnits);

                    foreach (AIAction action in unitActions)
                    {
                        SimBoard nextBoard = node.board.Clone();
                        SimulateAction(nextBoard, action);

                        var nextActionList = new List<AIAction>(node.actions) { action };
                        nextCandidates.Add(new BeamNode(
                            nextBoard,
                            nextActionList,
                            node.totalScore + action.score
                        ));
                    }
                }
            }

            if (nextCandidates.Count == 0) break;

            currentBeam = nextCandidates
                .OrderByDescending(n => n.totalScore)
                .Take(beamWidth)
                .ToList();
        }

        return currentBeam.Count > 0 ? currentBeam[0].actions : new List<AIAction>();
    }

    private static List<Unit> GetUnactedAIUnits(SimBoard board, List<Unit> allUnits, Faction aiFaction)
    {
        List<Unit> result = new List<Unit>();
        foreach (Unit u in allUnits)
        {
            if (u != null && u.faction == aiFaction && board.GetHp(u) > 0 && !board.IsActed(u))
                result.Add(u);
        }
        return result;
    }

    private static List<AIAction> GenerateUnitActions(SimBoard board, Unit actor, List<Unit> allUnits)
    {
        List<AIAction> actions = new List<AIAction>();
        Tile startTile = board.GetTileAt(board.GetPos(actor));
        if (startTile == null) return actions;

        UnitAI unitAI = actor.GetComponent<UnitAI>();
        AIPersonality p = unitAI != null ? unitAI.Personality : null;

        // 가상 보드에서 살아있는 플레이어 목록 수집
        List<Unit> alivePlayers = new List<Unit>();
        foreach (Unit u in allUnits)
        {
            if (u != null && u.faction == Faction.Player && board.GetHp(u) > 0)
                alivePlayers.Add(u);
        }

        Dictionary<Tile, Tile> reachable = Pathfinder.GetReachableTiles(board, startTile, actor);

        // HoldPosition 정책이면 제자리만 후보로 사용
        List<Tile> candidateTiles = new List<Tile> { startTile };
        if (p == null || p.MovePolicy != MovePolicy.HoldPosition)
        {
            foreach (Tile t in reachable.Keys)
            {
                if (t == startTile) continue;
                Unit occupant = board.GetUnitAt(t.GridPos);
                if (occupant == null && actor.CanMoveTo(t))
                    candidateTiles.Add(t);
            }
        }

        Tile bestApproachTile = startTile;
        float bestApproachScore = float.MinValue;
        Vector2Int bestApproachDir = Vector2Int.zero;

        foreach (Tile moveTile in candidateTiles)
        {
            Vector2Int moveDir = GetMoveDirection(reachable, startTile, moveTile);
            float posScore = EvaluatePositionOnly(board, actor, startTile, moveTile, unitAI, alivePlayers, p);

            if (p == null || p.CanAttack)
            {
                List<AIAction> tacticalActions = EvaluateSkillsFromTile(
                    board, actor, moveTile, reachable, moveDir, posScore, alivePlayers, p);
                actions.AddRange(tacticalActions);
            }

            if (posScore > bestApproachScore)
            {
                bestApproachScore = posScore;
                bestApproachTile = moveTile;
                bestApproachDir = moveDir;
            }
        }

        // 공격/스킬 각이 없을 때만 이동(또는 대기) 후보 1개 추가
        if (actions.Count == 0)
        {
            bool stayPut = (p != null && p.MovePolicy == MovePolicy.AttackRangeOnly);
            actions.Add(new AIAction
            {
                actor = actor,
                moveTile = stayPut ? startTile : bestApproachTile,
                targetUnit = null,
                targetTile = null,
                score = stayPut ? 0f : bestApproachScore,
                skill = null,
                cameFrom = reachable,
                moveDir = stayPut ? Vector2Int.zero : bestApproachDir
            });
        }

        return actions;
    }

    private static List<AIAction> EvaluateSkillsFromTile(
        SimBoard board, Unit actor, Tile moveTile, Dictionary<Tile, Tile> reachable,
        Vector2Int moveDir, float posScore, List<Unit> alivePlayers, AIPersonality p)
    {
        List<AIAction> results = new List<AIAction>();

        foreach (Unit target in alivePlayers)
        {
            Tile targetTile = board.GetTileAt(board.GetPos(target));
            if (targetTile == null) continue;

            Vector2Int relPos = targetTile.GridPos - moveTile.GridPos;
            float bestCombatScore = float.NegativeInfinity;
            SkillData bestSkill = null;
            bool foundValid = false;

            // 1. 일반 공격 평가
            if (actor.AttackOffsets.Contains(relPos))
            {
                BattleForecast forecast = CombatCalculator.Simulate(
                    actor, target, moveTile, targetTile, null, board, moveDir);
                bestCombatScore = CalculateForecastScore(forecast, target, p);
                bestSkill = null;
                foundValid = true;
            }

            // 2. 보유 스킬 평가
            if (actor.Skills != null)
            {
                foreach (SkillData skill in actor.Skills)
                {
                    if (skill == null || skill.targetType != SkillTargetType.Enemy) continue;
                    if (!skill.rangeOffsets.Contains(relPos)) continue;

                    BattleForecast forecast = CombatCalculator.Simulate(
                        actor, target, moveTile, targetTile, skill, board, moveDir);
                    float skillScore = CalculateForecastScore(forecast, target, p);

                    if (!foundValid || skillScore > bestCombatScore)
                    {
                        bestCombatScore = skillScore;
                        bestSkill = skill;
                        foundValid = true;
                    }
                }
            }

            if (foundValid)
            {
                results.Add(new AIAction
                {
                    actor = actor,
                    moveTile = moveTile,
                    targetUnit = target,
                    targetTile = targetTile,
                    score = posScore + bestCombatScore,
                    skill = bestSkill,
                    cameFrom = reachable,
                    moveDir = moveDir
                });
            }
        }

        return results;
    }

    private static float EvaluatePositionOnly(
        SimBoard board, Unit actor, Tile startTile, Tile moveTile,
        UnitAI unitAI, List<Unit> alivePlayers, AIPersonality p)
    {
        float score = 0f;
        float distWeight = p != null ? p.EnemyDistanceWeight : 1f;
        float escortWeight = p != null ? p.EscortProximityWeight : 0f;

        if (alivePlayers.Count > 0)
        {
            int minEnemyDist = int.MaxValue;
            foreach (Unit player in alivePlayers)
            {
                Vector2Int pPos = board.GetPos(player);
                int d = Mathf.Abs(moveTile.GridPos.x - pPos.x) + Mathf.Abs(moveTile.GridPos.y - pPos.y);
                if (d < minEnemyDist) minEnemyDist = d;
            }
            score -= minEnemyDist * distWeight;
        }

        if (unitAI != null && unitAI.EscortTarget != null && board.GetHp(unitAI.EscortTarget) > 0)
        {
            Vector2Int ePos = board.GetPos(unitAI.EscortTarget);
            int escortDist = Mathf.Abs(moveTile.GridPos.x - ePos.x) + Mathf.Abs(moveTile.GridPos.y - ePos.y);
            score -= escortDist * escortWeight;
        }

        if (moveTile != startTile)
            score -= 0.05f;

        float terrainScore = (moveTile.DefBonus + moveTile.SprBonus) * 1.5f;
        score += terrainScore;

        return score;
    }

    private static float CalculateForecastScore(BattleForecast forecast, Unit target, AIPersonality p)
    {
        float dmgWeight = p != null ? p.DamageWeight : 1f;
        float killBonus = p != null ? p.KillBonus : 50f;
        float lowHpWeight = p != null ? p.LowHpTargetWeight : 10f;
        float counterPenalty = p != null ? p.CounterRiskPenalty : 0.5f;
        float lethalPenalty = p != null ? p.LethalCounterPenalty : 100f;

        float score = 10f + forecast.damage * dmgWeight;

        if (forecast.defenderAfterHp == 0)
        {
            score += killBonus;
        }
        else
        {
            float missingHpRatio = 1f - ((float)forecast.defenderAfterHp / Mathf.Max(1, target.MaxHp));
            score += missingHpRatio * lowHpWeight;
        }

        if (forecast.defenderAfterHp > 0 && forecast.canCounter)
        {
            score -= forecast.counterDamage * counterPenalty;
            if (forecast.attackerAfterHp == 0)
                score -= lethalPenalty;
        }

        score += forecast.tacticalBonus;
        return score;
    }

    private static void SimulateAction(SimBoard board, AIAction action)
    {
        board.MoveUnit(action.actor, action.moveTile.GridPos);
        board.MarkActed(action.actor);

        if (action.targetUnit == null) return;

        Tile targetTile = board.GetTileAt(board.GetPos(action.targetUnit));
        BattleForecast forecast = CombatCalculator.Simulate(
            action.actor, action.targetUnit, action.moveTile, targetTile, action.skill, board, action.moveDir);

        board.ApplyDamage(action.targetUnit, forecast.damage);

        if (board.GetHp(action.targetUnit) > 0)
        {
            if (forecast.canCounter)
                board.ApplyDamage(action.actor, forecast.counterDamage);

            if (forecast.knockbackDestTile != null)
                board.MoveUnit(action.targetUnit, forecast.knockbackDestTile.GridPos);
        }
    }

    private static Vector2Int GetMoveDirection(Dictionary<Tile, Tile> cameFrom, Tile startTile, Tile moveTile)
    {
        if (moveTile == null || moveTile == startTile || cameFrom == null)
            return Vector2Int.zero;

        if (cameFrom.TryGetValue(moveTile, out Tile prevTile) && prevTile != null)
            return moveTile.GridPos - prevTile.GridPos;

        return Vector2Int.zero;
    }
}