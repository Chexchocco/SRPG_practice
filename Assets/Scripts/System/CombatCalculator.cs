using UnityEngine;

// 전투 예측 UI, 실제 전투 실행, AI 시뮬레이션이 공통으로 받아볼 결과 데이터
public struct BattleForecast
{
    public Unit attacker;
    public Unit defender;
    public int damage;
    public int attackerAfterHp;
    public int defenderAfterHp;
    public bool canCounter;
    public int counterDamage;
    // (추후 명중/치명 시스템 확정 시 hitRate, critRate 필드만 여기에 추가)
}

public static class CombatCalculator
{
    public static BattleForecast Simulate(Unit attacker, Unit defender, Tile atkTile, Tile defTile)
    {
        return Simulate(attacker, attacker.CurrentHp, atkTile, defender, defender.CurrentHp, defTile);
    }
    public static BattleForecast Simulate(
        Unit attacker, int atkCurrentHp, Tile atkTile,
        Unit defender, int defCurrentHp, Tile defTile)
    {
        int dmg = CalculateDamage(attacker, defender, atkTile, defTile);
        int defenderAfterHp = Mathf.Max(0, defCurrentHp - dmg);

        Vector2Int relPos = atkTile.GridPos - defTile.GridPos;
        bool canCounter = defender.AttackOffsets.Contains(relPos);
        int counterDmg = canCounter ? CalculateDamage(defender, attacker, defTile, atkTile) : 0;

        int actualTakenDmg = defenderAfterHp > 0 ? counterDmg : 0;
        int attackerAfterHp = Mathf.Max(0, atkCurrentHp - actualTakenDmg);

        return new BattleForecast
        {
            attacker = attacker, defender = defender,
            damage = dmg,
            attackerAfterHp = attackerAfterHp,
            defenderAfterHp = defenderAfterHp,
            canCounter = canCounter,
            counterDamage = counterDmg
        };
    }

    private static int CalculateDamage(Unit atkUnit, Unit defUnit, Tile atkTile, Tile defTile)
    {
        // 추후 지형 방어 보너스, 속성 상성 계수는 이 함수 한 곳에만 추가
        return Mathf.Max(1, atkUnit.Atk - defUnit.Def);
    }
}