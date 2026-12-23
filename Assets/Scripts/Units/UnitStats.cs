using System;
using UnityEngine;

public enum StatType
{
    MaxHp,
    Atk,
    Def,
    Wis,
    Spr,
    Agl,
    Luk
}

[System.Serializable]
public class UnitStats
{
    private const int StatCount = 7; // stat type에 들어가는 변수 개수 (rewind 되돌리기 떔에 좀 신경써야함)
    private const float BonusCapRatio = 0.1f; // 기본(고정) 스탯의 10% 상한
    private const int DefaultBonusChance = 10; // 임시 10% 확률

    private UnitData baseData;
 

    [SerializeField] private int level = 1;
    [SerializeField] private int curExp = 0;
    [SerializeField] private int unspentBonusPoints = 0; // Cap 초과 시 적립되는 분배용 포인트

    [SerializeField] private int rnCursor = 0;
    [SerializeField] private int[] fixedBonuses = new int[StatCount];  // 레벨업 고정 성장 누적
    [SerializeField] private int[] randomBonuses = new int[StatCount]; // 랜덤/노력치 성장 누적

    public int Level => level;
    public int CurExp => curExp;
    public int MaxExp => 100;
    public int UnspentBonusPoints => unspentBonusPoints;

    // 외부(Unit)에서 조회할 최종 영구 스탯
    public int MaxHp => GetTotalStat(StatType.MaxHp);
    public int Atk => GetTotalStat(StatType.Atk);
    public int Def => GetTotalStat(StatType.Def);
    public int Wis => GetTotalStat(StatType.Wis);
    public int Spr => GetTotalStat(StatType.Spr);
    public int Agl => GetTotalStat(StatType.Agl);
    public int Luk => GetTotalStat(StatType.Luk);

    public event Action<int> OnMaxHpIncreased;

    public UnitStats(UnitData data)
    {
        baseData = data;
        fixedBonuses = new int[StatCount];
        randomBonuses = new int[StatCount];
        rnCursor = 0;
    }

    public int GetBaseStat(StatType type)
    {
        return type switch
        {
            StatType.MaxHp => baseData.MaxHp,
            StatType.Atk => baseData.Atk,
            StatType.Def => baseData.Def,
            StatType.Wis => baseData.Wis,
            StatType.Spr => baseData.Spr,
            StatType.Agl => baseData.Agl,
            StatType.Luk => baseData.Luk,
            _ => 0
        };
    }

    private int NextRN()
    {
        int[] table = baseData.StatRnTable;
        if (table == null || table.Length == 0)
            return UnityEngine.Random.Range(0, 100);

        int value = table[rnCursor % table.Length];
        rnCursor++;
        return value;
    }


    // 태생 스탯 + 레벨업 고정 성장치 (보너스 Cap 계산의 기준)
    public int GetFixedStat(StatType type) => GetBaseStat(type) + fixedBonuses[(int)type];

    // 랜덤/노력치 추가 스탯 최대 상한 (현재 고정 스탯의 10%)
    public int GetBonusCap(StatType type) => Mathf.FloorToInt(GetFixedStat(type) * BonusCapRatio);

    public int GetRandomBonus(StatType type) => randomBonuses[(int)type];

    public int GetTotalStat(StatType type)
    {
        int idx = (int)type;
        return GetBaseStat(type) + fixedBonuses[idx] + randomBonuses[idx];
    }

    public void AddExp(int exp)
    {
        curExp += exp;
        while (curExp >= MaxExp)
        {
            curExp -= MaxExp;
            LevelUp();
        }
    }

    private void LevelUp()
    {
        level++;
        int prevMaxHp = MaxHp;

        // 1. 캐릭터 고유 고정 성장 적용
        fixedBonuses[(int)StatType.MaxHp] += baseData.hpGrowth;
        fixedBonuses[(int)StatType.Atk] += baseData.atkGrowth;
        fixedBonuses[(int)StatType.Def] += baseData.defGrowth;
        fixedBonuses[(int)StatType.Wis] += baseData.wisGrowth;
        fixedBonuses[(int)StatType.Spr] += baseData.sprGrowth;
        fixedBonuses[(int)StatType.Agl] += baseData.aglGrowth;
        fixedBonuses[(int)StatType.Luk] += baseData.lukGrowth;

        // 2. 임시 10% 랜덤 보너스 판정 (추후 전투 행동별 호출로 교체 가능)
        for (int i = 0; i < StatCount; i++)
        {
            TryGainBonusStat((StatType)i, DefaultBonusChance);
        }

        int hpGained = MaxHp - prevMaxHp;
        if (hpGained > 0)
        {
            OnMaxHpIncreased?.Invoke(hpGained);
        }

        Debug.Log($"[{baseData.UnitName}] Lv.{level} 달성 (공:{Atk}, 방:{Def}, 잔여 보너스:{unspentBonusPoints})");
    }

    /// <summary>
    /// 확률 판정 후 보너스 스탯 +1 시도. Cap 초과 시 unspentBonusPoints로 적립.
    /// </summary>
    public bool TryGainBonusStat(StatType type, int chancePercent = DefaultBonusChance)
    {
        if (NextRN() >= chancePercent)
            return false;

        int idx = (int)type;
        int cap = GetBonusCap(type);

        if (randomBonuses[idx] < cap)
        {
            randomBonuses[idx]++;
            if (type == StatType.MaxHp)
                OnMaxHpIncreased?.Invoke(1);
        }
        else
        {
            unspentBonusPoints++;
        }

        return true;
    }

    /// <summary>
    /// 추후 거점/UI에서 적립된 unspentBonusPoints를 원하는 스탯에 분배할 때 호출
    /// </summary>
    public bool SpendBonusPoint(StatType type)
    {
        if (unspentBonusPoints <= 0) return false;

        int idx = (int)type;
        if (randomBonuses[idx] >= GetBonusCap(type)) return false;

        unspentBonusPoints--;
        randomBonuses[idx]++;

        if (type == StatType.MaxHp)
            OnMaxHpIncreased?.Invoke(1);

        return true;
    }

    // 역행 연동용 백업 구조체
    public struct Snapshot
    {
        public int level;
        public int curExp;
        public int unspentBonusPoints;
        public int rnCursor;
        public int[] fixedBonuses;
        public int[] randomBonuses;
    }

    public Snapshot CreateSnapshot() => new Snapshot
    {
        level = level,
        curExp = curExp,
        unspentBonusPoints = unspentBonusPoints,
        rnCursor = rnCursor,
        fixedBonuses = (int[])fixedBonuses.Clone(),
        randomBonuses = (int[])randomBonuses.Clone()
    };

    public void RestoreSnapshot(Snapshot snap)
    {
        level = snap.level;
        curExp = snap.curExp;
        unspentBonusPoints = snap.unspentBonusPoints;
        rnCursor = snap.rnCursor;
        fixedBonuses = (int[])snap.fixedBonuses.Clone();
        randomBonuses = (int[])snap.randomBonuses.Clone();
    }
}