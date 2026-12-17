using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;
public class BattleUI : MonoBehaviour
{
    [SerializeField] private UnitManager unitManager;
    [SerializeField] private GameObject actionMenuPanel; // 켜고 끌 패널만 따로 참조

    [SerializeField] private GameObject InfoPanel; // 켜고 끌 패널만 따로 참조
    [SerializeField] private TextMeshProUGUI  unitInfoText; // 켜고 끌 패널만 따로 참조
    [SerializeField] private TextMeshProUGUI tileNameText; // 켜고 끌 패널만 따로 참조

    [SerializeField] private Button attackButton;
    [SerializeField] private Button waitButton;
    [SerializeField] private Button cancelButton;

    [SerializeField] private GameObject resultPanel;
    [SerializeField] private TextMeshProUGUI resultText;
    [SerializeField] private Button restartButton;
    
    //전투예측 관련
    [SerializeField] private GameObject HoverInfoPanel, battleForecastPanel;
    [SerializeField] private TextMeshProUGUI attackerNameText , attackerHpText , attackerDmgText;
    [SerializeField] private TextMeshProUGUI defenderNameText , defenderHpText, defenderDmgText;
// - attackerNameText, attackerHpText, attackerDmgText (TextM,eshProUGUI)
// - defenderNameText, defenderHpText, defenderDmgText (TextMeshProUGUI)

    private void Awake()
    {
        if (unitManager == null)
        {
            Debug.LogWarning("[BattleUI] UnitManager가 인스펙터에 연결되지 않아 씬에서 자동으로 찾습니다.");
            unitManager = FindFirstObjectByType<UnitManager>();

            if (unitManager == null)
            {
                Debug.LogError("[BattleUI] 씬에 UnitManager가 존재하지 않습니다!");
                return;
            }
        }

        // 이벤트 구독
        unitManager.OnActionMenuToggled += SetActionMenu;
        unitManager.OnTileHovered += ShowTileInfo;
        unitManager.OnBattleEnded += ShowBattleResult;
        unitManager.OnBattleForecastChanged += ShowBattleForecast;
        // 버튼 클릭 연결
        attackButton.onClick.AddListener(unitManager.OnSelectAttack);
        waitButton.onClick.AddListener(unitManager.OnSelectWait);
        cancelButton.onClick.AddListener(unitManager.OnCancelMove);
        restartButton.onClick.AddListener(RestartBattle);
        // 게임 시작 시 패널 숨김
        SetActionMenu(false);
        resultPanel.SetActive(false);
        battleForecastPanel.SetActive(false);
    }

    public void SetActionMenu(bool isActive)
    {
        if (actionMenuPanel != null)
            actionMenuPanel.SetActive(isActive);
    }

    private void OnDestroy()
    {
        if (unitManager != null)
        {
            unitManager.OnActionMenuToggled -= SetActionMenu;
            unitManager.OnTileHovered -= ShowTileInfo;
            unitManager.OnBattleEnded -= ShowBattleResult;
            unitManager.OnBattleForecastChanged -= ShowBattleForecast;
        }
    }
    public void ShowTileInfo(Tile tile)
    {
        if(tile == null)
        {
            InfoPanel.SetActive(false);
        }
        else
        {
            InfoPanel.SetActive(true);
            tileNameText.text = tile.tileData.TileName;
            if(tile.occupyingUnit != null)
            {
                unitInfoText.text = tile.occupyingUnit.name;
            }
            else
            {
                unitInfoText.text = "";
            }
        }   

    }

    private void ShowBattleResult(bool isVictory)
    {
        if (resultPanel != null)
        {
            resultPanel.SetActive(true);
            resultText.text = isVictory ? "승리" : "패배";
        }
        
    }

    private void RestartBattle()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void ShowBattleForecast(BattleForecast? forecastData)
    {
        if (forecastData == null)
        {
            battleForecastPanel.SetActive(false);
            return;
        }
        BattleForecast forecast = forecastData.Value;
        HoverInfoPanel.SetActive(false);
        battleForecastPanel.SetActive(true);

        attackerNameText.text = forecast.attacker.UnitName;
        attackerHpText.text = forecast.attackerAfterHp == 0
            ? $"HP  {forecast.attacker.CurrentHp} → <color=#FF5555>0 [위험!]</color>"
            : $"HP  {forecast.attacker.CurrentHp} → {forecast.attackerAfterHp}";
        attackerDmgText.text = $"피해  <color=#66CCFF>{forecast.damage}</color>";

        defenderNameText.text = forecast.defender.UnitName;
        defenderHpText.text = forecast.defenderAfterHp == 0
            ? $"HP  {forecast.defender.CurrentHp} → <color=#FFD700>0 [격파!]</color>"
            : $"HP  {forecast.defender.CurrentHp} → {forecast.defenderAfterHp}";
        defenderDmgText.text = forecast.canCounter
            ? $"반격  <color=#FF7777>{forecast.counterDamage}</color>"
            : "반격  <color=#888888>-</color>";
    }

    public void HideBattleForecast()
    {
        battleForecastPanel.SetActive(false);
    }
}