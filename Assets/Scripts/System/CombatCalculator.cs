using UnityEngine;

// 전투 예측 UI, 실제 전투 실행, AI 시뮬레이션이 공통으로 받아볼 결과 데이터
public struct BattleForecast
{
    public Unit attacker;
    public Unit defender;
    public int damage;
    public int hitChance;        
    public int critChance;       
    public int defenderAfterHp;  

    public bool canCounter;
    public int counterDamage;
    public int counterHitChance;
    public int counterCritChance;
    public int attackerAfterHp;
    
}

public static class CombatCalculator
{
    public static BattleForecast Simulate
    (Unit attacker, Unit defender, Tile atkTile, Tile defTile, int bonusHit = 0, int bonusCrit = 0)
    {
        return Simulate(attacker, attacker.CurrentHp, atkTile, defender, defender.CurrentHp, defTile, bonusHit, bonusCrit );
    }
    public static BattleForecast Simulate(
        Unit attacker, int atkCurrentHp, Tile atkTile,
        Unit defender, int defCurrentHp, Tile defTile,
        int bonusHit = 0, int bonusCrit = 0)
    {
        int dmg = CalculateDamage(attacker, defender, atkTile, defTile);
        int defenderAfterHp = Mathf.Max(0, defCurrentHp - dmg);

        Vector2Int relPos = atkTile.GridPos - defTile.GridPos;
        bool canCounter = defender.AttackOffsets.Contains(relPos);
        int counterDmg = canCounter ? CalculateDamage(defender, attacker, defTile, atkTile) : 0;

        int hitChance = Mathf.Clamp(Mathf.RoundToInt((float)attacker.Agl / Mathf.Max(1, defender.Agl) * 90f), 0, 100);
        int critChance = Mathf.Clamp(Mathf.RoundToInt((float)attacker.Luk / Mathf.Max(1, defender.Luk) * 90f), 0, 100);

        int actualTakenDmg = defenderAfterHp > 0 ? counterDmg : 0;
        int attackerAfterHp = Mathf.Max(0, atkCurrentHp - actualTakenDmg);

        int counterHitChance = Mathf.Clamp(Mathf.RoundToInt((float)defender.Agl / Mathf.Max(1, attacker.Agl) * 90f), 0, 100);
        int counterCritChance = Mathf.Clamp(Mathf.RoundToInt((float)defender.Luk / Mathf.Max(1, attacker.Luk) * 90f), 0, 100);  

        return new BattleForecast
        {
            attacker = attacker, defender = defender,
            damage = dmg,
            hitChance = Mathf.Clamp(hitChance + bonusHit, 0, 100),
            critChance = Mathf.Clamp(critChance + bonusCrit, 0, 100),
            defenderAfterHp = defenderAfterHp,
            canCounter = canCounter,
            counterDamage = counterDmg,
            counterHitChance = counterHitChance,
            counterCritChance = counterCritChance,
            attackerAfterHp = attackerAfterHp
            
        };
    }

    private static int CalculateDamage(Unit atkUnit, Unit defUnit, Tile atkTile, Tile defTile)
    {
        // 추후 지형 방어 보너스, 속성 상성 계수는 이 함수 한 곳에만 추가
        return Mathf.Max(1, atkUnit.Atk - defUnit.Def);
    }
}