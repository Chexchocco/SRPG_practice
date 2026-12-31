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
    
    public Tile atkTile; // 공격자 위치 타일인데, ai는 실제 움직이고 하는게 아니니까 일단 새로 만듦
    public Tile knockbackDestTile; // 밀려난 최종 도착 타일 (안 밀리면 null 또는 원래 타일)
    public Unit collidedUnit;      // 밀려나면서 부딪힌 다른 유닛
    public float tacticalBonus; // 전술적 점수? 같은거
}

public static class CombatCalculator
{
    public static BattleForecast Simulate
    (Unit attacker, Unit defender, Tile atkTile, Tile defTile, int bonusHit = 0, int bonusCrit = 0, SkillData skill = null, IBoardView gridManager = null, Vector2Int moveDir = default)
    {
        return Simulate(attacker, attacker.CurrentHp, atkTile, defender, defender.CurrentHp, defTile, bonusHit, bonusCrit , skill, gridManager , moveDir);
    }
    public static BattleForecast Simulate(
    Unit attacker, Unit defender, Tile atkTile, Tile defTile,
    SkillData skill = null, IBoardView gridManager = null, Vector2Int moveDir = default)
    {
        return Simulate(attacker, attacker.CurrentHp, atkTile, defender, defender.CurrentHp, defTile,
            0, 0, skill, gridManager, moveDir);
    }
    public static BattleForecast Simulate(
        Unit attacker, int atkCurrentHp, Tile atkTile,
        Unit defender, int defCurrentHp, Tile defTile,
        int bonusHit = 0, int bonusCrit = 0, SkillData skill = null, IBoardView gridManager = null, Vector2Int moveDir = default)
    { //위 아래다 매개변수 맞춰주기 + 여기선 rn같은거 굴리지말기
        BattleForecast forecast = new BattleForecast();


        Vector2Int relPos = atkTile.GridPos - defTile.GridPos;
        forecast.attacker = attacker;
        forecast.defender = defender;
        forecast.atkTile = atkTile;
        forecast.damage = 0;
        forecast.canCounter = defender.AttackOffsets.Contains(relPos);
        forecast.counterDamage = forecast.canCounter ? CalculateDamage(defender, attacker) : 0;

        int baseHit = Mathf.Clamp(Mathf.RoundToInt((float)attacker.Agl / Mathf.Max(1, defender.Agl) * 90f), 0, 100);
        int baseCrit = Mathf.Clamp(Mathf.RoundToInt((float)attacker.Luk / Mathf.Max(1, defender.Luk) * 90f), 0, 100);

        forecast.attackerAfterHp = Mathf.Max(0, atkCurrentHp - forecast.counterDamage);

        forecast.counterHitChance = Mathf.Clamp(Mathf.RoundToInt((float)defender.Agl / Mathf.Max(1, attacker.Agl) * 90f), 0, 100);
        forecast.counterCritChance = Mathf.Clamp(Mathf.RoundToInt((float)defender.Luk / Mathf.Max(1, attacker.Luk) * 90f), 0, 100);  

        if (skill == null)
        {
            forecast.damage =CalculateDamage(attacker, defender);
            forecast.defenderAfterHp = Mathf.Max(0, defCurrentHp - forecast.damage);

            forecast.hitChance = baseHit;
            forecast.critChance = baseCrit;
            
        }
        else
        {
            int skillHitBonus = skill != null ? skill.hitBonus : 0;
            int skillCritBonus = skill != null ? skill.critBonus : 0;
            forecast.canCounter = skill.canBeCountered && defender.AttackOffsets.Contains(relPos);
            
            forecast.hitChance = Mathf.Clamp(baseHit + bonusHit + skillHitBonus, 0, 100);
            forecast.critChance = Mathf.Clamp(baseCrit + bonusCrit + skillCritBonus, 0, 100);

            foreach (SkillEffect effect in skill.effects)
            {
                effect.ModifyForecast(ref forecast, attacker, defender, gridManager, moveDir);   
                //조금 구조가 이상한데 나중에 깔끔하게 하자
            }
            
            
        }

        return forecast;
    }

    public static int CalculateDamage(Unit attacker, Unit defender,
    float multiplier = 1.0f, bool isMagical = false, Tile defenderTileOverride = null)
    {
        // 추후 지형 방어 보너스, 속성 상성 계수는 이 함수 한 곳에만 추가
        Tile defTile = defenderTileOverride ?? defender.CurrentTile;
        int terrainDef = defTile != null ? defTile.DefBonus : 0;
        int terrainSpr = defTile != null ? defTile.SprBonus : 0;

        int raw = isMagical
            ? (attacker.Wis - (defender.Spr + terrainSpr))
            : (attacker.Atk - (defender.Def + terrainDef));

        return Mathf.Max(1, (int)(raw * multiplier));
    }
}