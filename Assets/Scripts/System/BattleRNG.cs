using System.Collections.Generic;
using UnityEngine;

public static class BattleRNG
{
    private static List<int> rnTable = new List<int>();
    public static int Cursor { get; private set; }

    // 전투 시작(UnitManager.Start) 시 1번 호출
    public static void Init(int seed, int size = 500)
    {
        rnTable.Clear();
        Cursor = 0;
        System.Random prng = new System.Random(seed);
        for (int i = 0; i < size; i++)
        {
            rnTable.Add(prng.Next(0, 100)); // 0 ~ 99
        }
    }

    // 실제 명중/치명 판정할 때만 호출 
    public static int NextRN()
    {
        if (rnTable.Count == 0) Init(System.Environment.TickCount);
        int val = rnTable[Cursor % rnTable.Count];
        Cursor++;
        return val;
    }

    // 무르기 시 과거 커서 위치로 되감기
    public static void RestoreCursor(int savedCursor)
    {
        Cursor = savedCursor;
    }
}