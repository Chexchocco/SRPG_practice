using UnityEngine;

public class Tile : MonoBehaviour
{
    [Header("Visual")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Color baseColor = new Color(0.85f, 0.85f, 0.85f);
    [SerializeField] private Color offsetColor = new Color(0.75f, 0.75f, 0.75f);

    [SerializeField] private Color highlightColor = new Color(0.4f, 0.7f, 1f);

    [SerializeField] private Color wallColor = new Color(0.25f, 0.25f, 0.25f);
    private Color defaultColor;

    [Header("Data")]
    public Vector2Int GridPos { get; private set; }
    public bool isWalkable = true;
    public Unit occupyingUnit; 
    public TileData tileData;

    public TerrainType TerrainType => tileData.TerrainType;
    public Color TerrainColor => tileData.TerrainColor;

    public int DefBonus => tileData != null ? tileData.defBonus : 0;
    public int SprBonus => tileData != null ? tileData.sprBonus : 0;

 
    private bool isActionOn;
    private Color actionColor;
    private bool isDangerOn;
    private bool blendWithDanger;
    public void Init(Vector2Int gridPos, TileData tiledata)
    {
        GridPos = gridPos;
        tileData = tiledata;
        name = $"Tile ({gridPos.x}, {gridPos.y})";

        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();

        // 체커보드 패턴으로 칸 구분하기 쉽게 색상 지정
        bool isOffset = (gridPos.x + gridPos.y) % 2 == 1;
        //
        if(tileData != null)
        {
            defaultColor = isOffset ? Color.Lerp(TerrainColor, Color.black, 0.08f) : TerrainColor;
        }
        else
        {
            defaultColor = isOffset ? offsetColor : baseColor;    
        }
        spriteRenderer.color = defaultColor;
    }

    public void HandleTurnStart(Unit unit)
    {
        if (unit == null || tileData == null) return;

        if (tileData.turnStartHealRatio > 0f && unit.CurrentHp < unit.Stats.MaxHp)
        {
            int healAmount = Mathf.Max(1, Mathf.RoundToInt(unit.Stats.MaxHp * tileData.turnStartHealRatio));
            unit.SetHp(Mathf.Min(unit.Stats.MaxHp, unit.CurrentHp + healAmount));
        }
    }

    

    public void SetHighlight(bool active, Color color = default, bool blendWithDanger = true)
    {
        isActionOn = active;
        if (active) 
        {
            actionColor = color;
            this.blendWithDanger = blendWithDanger;
        }
        UpdateVisual();
    }
    public void SetDangerHighlight(bool active)
    {
        isDangerOn = active;
        UpdateVisual();
    }

    private void UpdateVisual()
    {
        // 1. 이동/공격 범위와 위험 범위가 겹칠 때 (보라색 혼합)
        if (isActionOn && isDangerOn && blendWithDanger)
        {
            spriteRenderer.color = Color.purple;
        }
        // 2. 일반 이동/공격 범위만 켜져 있을 때
        else if (isActionOn)
        {
         
            spriteRenderer.color = actionColor;
        }
        // 3. 전체 위험 범위만 켜져 있을 때
        else if (isDangerOn)
        {
            spriteRenderer.color = Color.softRed;
        }
        // 4. 둘 다 꺼져 있을 때
        else
        {
            spriteRenderer.color = defaultColor;
        }
    }
}