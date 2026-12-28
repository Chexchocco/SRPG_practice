using System;
using UnityEngine;
using System.Collections.Generic;
public class RewindManager : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    [Header("References")]
    [SerializeField] private GridManager gridManager;
    [SerializeField] private TurnManager turnManager;
    [SerializeField] private GridHighlighter gridHighlighter;
    [SerializeField] private TurnHistory turnHistory  = new TurnHistory();
    

    private int previewSnapshotIndex = -1;
    public Unit heroUnit; 
    public ForesightGauge heroForesight;
    private int boostTier = 0;

    public bool CanUndo => turnHistory.CanUndo;
    public int Snapshots => turnHistory.Snapshots.Count;
    public void SaveSnapshot(List<Unit> allUnits,  Unit actingUnit, Tile originTile, string desc = "") 
    => turnHistory.SaveSnapshot(allUnits, BattleRNG.Cursor, heroForesight != null ? heroForesight.Current : 0, turnManager.TurnCount,  actingUnit, originTile, desc);

    private List<Unit> allUnits;
    public event Action<Unit, bool> OnUnitAliveStateChanged; // (대상 유닛, 생존 여부)

    public void Init(List<Unit> Units)
    {
        allUnits = Units;
    }

    public void ApplySnapshotVisuals(int index = -1)
    {
        TurnSnapshot snap;
        if(index == -1)
        {
            //기본 케이스
            
            previewSnapshotIndex = turnHistory.Snapshots.Count - 2;
            snap = turnHistory.Snapshots[previewSnapshotIndex];
        }
        else
        {
            snap = turnHistory.Snapshots[index];
        }


        if (snap == null) return;

        foreach (Unit u in allUnits)
        {
            if (u != null && u.CurrentTile != null)
                u.CurrentTile.occupyingUnit = null;
        }

        foreach (UnitSnapshot s in snap.units)
        {
            Unit u = s.unit;
            if (u == null) continue;

            if (s.isAlive)
            {
                if (!u.gameObject.activeSelf)
                {
                    u.gameObject.SetActive(true);
                    OnUnitAliveStateChanged?.Invoke(u, true); // UnitManager에게 부활 통보
                }
                if (u.Status != null)
                    u.Status.RestoreEffects(s.statuses);

                Tile targetTile = gridManager.GetTileAt(s.gridPos);
                u.ReturnToTile(targetTile);
                u.SetHp(s.currentHp);
                u.SetHasActed(s.hasActed);
                u.Stats.RestoreSnapshot(s.statSnapshot);
            }
            else if (u.gameObject.activeSelf)
            {
                u.gameObject.SetActive(false);
                OnUnitAliveStateChanged?.Invoke(u, false); // UnitManager에게 비활성화 통보
            }
        }

        gridHighlighter.RefreshGlobalDangerZone(allUnits);
    }
    

    public bool ConfirmRewind()
    {
        if (previewSnapshotIndex < 0 || previewSnapshotIndex >= turnHistory.Snapshots.Count - 1) return false;

        // 탈진 잠금 또는 예측력 부족 체크
        bool isLocked = heroUnit != null && heroUnit.Status != null && heroUnit.Status.IsForesightLocked;
        if (isLocked)
        {
            Debug.Log("탈진 상태라 시간 역행을 확정할 수 없습니다.");
            return false;
        }
        if (heroForesight != null && !heroForesight.CanSpend(1))
        {
            Debug.Log("예측력이 부족합니다.");
            return false;
        }
        StatusEffect carriedExhausted = ExtractHeroExhausted(turnHistory.Snapshots[turnHistory.Snapshots.Count - 1]);
        
        TurnSnapshot snap = turnHistory.RewindTo(previewSnapshotIndex);
        if (snap == null) return false;

        int turnDiff = turnManager.TurnCount - snap.turnNumber;

        // 확정 시점의 시각 상태 반영 후 페널티 적용
        ApplySnapshotVisuals(previewSnapshotIndex);

        if (heroForesight != null)
        {
            if (turnDiff == 0)
            {
                heroForesight.Spend(1);
                if (carriedExhausted != null)
                    heroUnit?.Status?.AddStatus(carriedExhausted);
            }
            else if (turnDiff > 0)
            {
                heroForesight.ApplyRewindPenalty(turnDiff, turnDiff * 2);
                heroUnit?.Status?.AddStatus(new StatusEffect
                {
                    type = StatusType.Exhausted,
                    remainingTurns = 1,
                    atkMod = -2,
                    defMod = -2,
                });
                turnManager.RestoreTurnCount(snap.turnNumber);
            }
        }

        SyncHeroExhaustedToSnapshot(turnHistory.Snapshots[turnHistory.Snapshots.Count - 1]);

        BattleRNG.RestoreCursor(snap.rngCursor);
        previewSnapshotIndex = -1;
        
        return true;
    }
    public void CancelRewind()
    {
        ApplySnapshotVisuals(turnHistory.Snapshots.Count - 1);
        previewSnapshotIndex = -1;
    }

    public void UpSnapIndex()
    {
        previewSnapshotIndex = Mathf.Max(0, previewSnapshotIndex - 1);
        ApplySnapshotVisuals(previewSnapshotIndex);
    }

    public void DownSnapIndex()
    {
         int maxUndoIndex = turnHistory.Snapshots.Count - 2;
        previewSnapshotIndex = Mathf.Min(maxUndoIndex, previewSnapshotIndex + 1);
        ApplySnapshotVisuals(previewSnapshotIndex);
    }

    public void ForesightBoost()
    {
        if(heroForesight != null && heroForesight.CanSpend(1))
        {
            int nextTier = (boostTier + 1) % 3;
            if(nextTier == 0 || heroForesight.CanSpend(nextTier))
            {
                boostTier =nextTier;
            }
        }
    }
    public int GetBoostTier()
    {
        return boostTier;
    }


    private StatusEffect ExtractHeroExhausted(TurnSnapshot presentSnap)
    {
        if (presentSnap == null || heroUnit == null) return null;

        foreach (UnitSnapshot s in presentSnap.units)
        {
            if (s.unit != heroUnit || s.statuses == null) continue;

            foreach (StatusEffect eff in s.statuses)
            {
                if (eff != null && eff.type == StatusType.Exhausted)
                {
                    return new StatusEffect
                    {
                        type = eff.type,
                        remainingTurns = eff.remainingTurns,
                        atkMod = eff.atkMod,
                        defMod = eff.defMod
                    };
                }
            }
        }
        return null;
}

    private void SyncHeroExhaustedToSnapshot(TurnSnapshot latestSnap)
    {
        if (latestSnap == null || heroUnit == null || heroUnit.Status == null) return;

        StatusEffect currentExhausted = heroUnit.Status.GetStatusClone(StatusType.Exhausted);
        if (currentExhausted == null) return;

        foreach (UnitSnapshot s in latestSnap.units)
        {
            if (s.unit == heroUnit && s.statuses != null)
            {
                s.statuses.RemoveAll(e => e != null && e.type == StatusType.Exhausted);
                s.statuses.Add(currentExhausted);
                break;
            }
        }
    }





    private void OnGUI()
    {
        if (previewSnapshotIndex < 0 || previewSnapshotIndex >= turnHistory.Snapshots.Count) return;

        GUIStyle boxStyle = new GUIStyle(GUI.skin.box);
        GUIStyle labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 15,
            richText = true
        };

        int count = turnHistory.Snapshots.Count;
        float panelWidth = 340f;
        float panelHeight = 95f + count * 26f;
        float startX = Screen.width - panelWidth - 30f;

        GUI.Box(new Rect(startX, 15, panelWidth, panelHeight), "", boxStyle);
        GUI.Label(new Rect(startX + 12, 22, panelWidth - 24, 25),
            "<b>[시간 역행 선택]</b> ↑/↓: 이동 | Enter: 확정 | Z: 취소", labelStyle);

        for (int i = 0; i < count; i++)
        {
            TurnSnapshot s = turnHistory.Snapshots[i];
            bool isPresent = (i == count - 1);
            bool isSelected = (i == previewSnapshotIndex);

            string prefix = isSelected ? "<color=#FFD700>▶ </color>" : "   ";
            string suffix = isPresent ? " <color=#AAAAAA>(현재)</color>" : "";
            GUI.Label(new Rect(startX + 12, 50 + i * 26, panelWidth - 24, 24),
                $"{prefix}[{i}] {s.description}{suffix}", labelStyle);
        }

        TurnSnapshot targetSnap = turnHistory.Snapshots[previewSnapshotIndex];
        int diff = turnManager.TurnCount - targetSnap.turnNumber;
        string costInfo = diff == 0
            ? "<color=#66CCFF>예상 비용: 예측력 1 소모</color>"
            : $"<color=#FF6666>예상 반동: 최대치 -{diff}, 현재 -{diff * 2}, 탈진(1턴)</color>";

        GUI.Label(new Rect(startX + 12, 55 + count * 26, panelWidth - 24, 25), costInfo, labelStyle);
    }
    
}
