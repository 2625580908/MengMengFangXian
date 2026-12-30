using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using TMPro;
using UnityEngine;

public class TurretUpgrade : MonoBehaviour
{
    [Header("Price")]
    [SerializeField]int aoe_1to2;
    [SerializeField]int aoe_2to3;
    [SerializeField]int shoot_1to2;
    [SerializeField]int shoot_2to3;
    [SerializeField]int lazer_1to2;
    [SerializeField]int lazer_2to3;
    [SerializeField]int stone_1to2;
    [SerializeField]int stone_2to3;
    private int _1to2 = 100;
    private int _2to3 = 150;
    
    [Header("AOE Properties")]
    [SerializeField] private int aoe_Damage;
    [SerializeField] private int aoe_SlowDownTime;
    [SerializeField] private float aoe_CD;
    
    [Header("Shoot Properties")]
    [SerializeField] private float shoot_Range;
    [SerializeField] float shoot_CD = 1f;
    [SerializeField] float shoot_turnSpeed = 1f;
    
    [Header("Stone Properties")]
    [SerializeField] private float stone_CD;
    
    [Header("Lazer Properties")]
    [SerializeField] private float lazer_CD;
    [SerializeField] private int lazer_BurnDamage;
    [SerializeField] private float lazer_BuranDuration;
    
    [Header("SFX")]
    public string turretSelected = "Selected";
    public string turretLevelUp = "Up";
    public string turretLevelDown = "Down";
    private int sfxID;

    private int _curlevel;
    private TurretLevel _turretLevel;
    private CuteDefense.Runtime.TowerSlotBinding configuredSlot;
    private TabletopTarget outlinedTower;
    private TurretShoot _turretShoot;
    private TurrentAOE _turrentAoe;
    private TurretThrowStone _turretThrowStone;
    private TurretLazer _turretLazer;
    
    private string _turretTag;

    private int _money;
    private readonly Dictionary<TurretLevel, Stack<int>> paidCosts = new Dictionary<TurretLevel, Stack<int>>();

    private Ray ray;
    
    [Header("UI")]
    [SerializeField] private GameObject UI;
    [SerializeField] private bool chapterSelection;
    public TextMeshProUGUI upgradeMoney;
    public TextMeshProUGUI downgradeMoney;
    public GameObject UpgradeButtonUI;
    public GameObject DowngradeButtonUI;
    public CuteDefense.Runtime.TowerSlotBinding SelectedTower => UI != null && UI.activeSelf ? configuredSlot : null;
    public GameObject UpgradePanel => UI;
    
    private void Start()
    {
        _money = PlayerStats.Money;
    }

    private void OnEnable()
    {
        if (!chapterSelection) VRPointerInput.WorldClicked += OnWorldPointerClicked;
    }

    private void OnDisable()
    {
        VRPointerInput.WorldClicked -= OnWorldPointerClicked;
    }

    public void Update()
    {
        if (chapterSelection)
        {
            if (UI.activeSelf) RefreshChapterButtons();
            return;
        }
        if (_curlevel <= 1 || !LevelStatus.CanRefund)
        {
            DowngradeButtonUI.SetActive(false);
        }
        else
        {
            DowngradeButtonUI.SetActive(true);
        }

        if (!LevelStatus.CanUpgrade || _curlevel >= (configuredSlot != null ? configuredSlot.MaxLevel : 3))
        {
            UpgradeButtonUI.SetActive(false);
        }
        else
        {
            UpgradeButtonUI.SetActive(true);
        }

        switch (_turretTag)
        {
            case "Shoot":
                _1to2 = shoot_1to2;
                _2to3 = shoot_2to3;
                break;
            case "AOE":
                _1to2 = aoe_1to2;
                _2to3 = aoe_2to3;
                break;
            case "ThrowStone":
                _1to2 = stone_1to2;
                _2to3 = stone_2to3;
                break;
            case "Lazer":
                _1to2 = lazer_1to2;
                _2to3 = lazer_2to3;
                break;
        }
    }

    private void OnWorldPointerClicked(RaycastHit pointerHit)
    {
        if (pointerHit.collider == null)
            return;

        var proxy = pointerHit.collider.GetComponentInParent<TabletopHitProxy>();
        var turret = proxy != null && proxy.target != null
            ? proxy.target.GetComponentInParent<TurretLevel>()
            : pointerHit.collider.GetComponentInParent<TurretLevel>();
        SelectTurret(turret);
    }

    private void FixedUpdate()
    {
        RefreshSelection();
    }

    public void RefreshSelection()
    {
        _money = LevelStatus.Money;
        if (configuredSlot != null)
        {
            upgradeMoney.text = configuredSlot.Level < configuredSlot.MaxLevel ? "-" + configuredSlot.UpgradeCost : "N/A";
            downgradeMoney.text = configuredSlot.Level > 1 ? "+" + configuredSlot.Refund : "N/A";
            return;
        }
        if (_curlevel == 1)
        {
            upgradeMoney.text = "-" + _1to2.ToString();
            downgradeMoney.text = "N/A";
        }
        else if (_curlevel == 2)
        {
            upgradeMoney.text = "-" + _2to3.ToString();
            downgradeMoney.text = "+" + _1to2.ToString();
        }
        else if (_curlevel == 3)
        {
            upgradeMoney.text = "N/A";
            downgradeMoney.text = "+" + _2to3.ToString();
        }
    }

    public void UpgradeButton()
    {
        if (chapterSelection && (SelectedTower == null || Time.timeScale <= 0)) return;
        if (!LevelStatus.CanUpgrade || _turretLevel == null) return;
        _money = LevelStatus.Money;
        if (configuredSlot != null)
        {
            if (configuredSlot.TryUpgrade()) AudioManager.Instance?.PlaySFX(turretLevelUp);
            _curlevel = configuredSlot.Level; GameEvents.Instance.UpdateDisplay(); return;
        }
        if (_curlevel >= 3)
        {
            Debug.Log("The turret is max level!");
        }
        else if (_curlevel == 1 && _money >= _1to2)
        {
            LevelStatus.Money -= _1to2;
            RecordCost(_1to2);
            UpLevel();
        }
        else if(_curlevel == 2 && _money >= _2to3)
        {
            LevelStatus.Money -= _2to3;
            RecordCost(_2to3);
            UpLevel();
        }
        else
        {
            Debug.Log("---POOR---");
        }
        GameEvents.Instance.UpdateDisplay();
    }

    private void RecordCost(int cost)
    {
        if (!paidCosts.TryGetValue(_turretLevel, out var costs))
            paidCosts.Add(_turretLevel, costs = new Stack<int>());
        costs.Push(cost);
    }

    public void DowngradeButton()
    {
        if (chapterSelection && (SelectedTower == null || Time.timeScale <= 0)) return;
        if (!LevelStatus.CanRefund || _turretLevel == null) return;
        if (configuredSlot != null)
        {
            if (configuredSlot.TryDowngrade()) AudioManager.Instance?.PlaySFX(turretLevelDown);
            _curlevel = configuredSlot.Level; GameEvents.Instance.UpdateDisplay(); return;
        }
        if (_curlevel > 1 && paidCosts.TryGetValue(_turretLevel, out var costs) && costs.Count > 0)
        {
            LevelStatus.Money += costs.Pop();
            DownLevel();
        }
        GameEvents.Instance.UpdateDisplay();
    }

    public void SelectTower(CuteDefense.Runtime.TowerSlotBinding tower)
    {
        if (chapterSelection && (tower == null || tower.Config == null || !LevelStatus.CanUpgrade || Time.timeScale <= 0))
        {
            CloseUpgradeMenu();
            return;
        }
        SelectTurret(tower != null ? tower.GetComponent<TurretLevel>() : null);
        if (chapterSelection && UI.activeSelf)
        {
            if (TabletopLevel.Instance?.ChapterBoardControls == true)
            {
                if (outlinedTower != null) outlinedTower.Selected = false;
                outlinedTower = tower.GetComponentInChildren<TabletopTarget>();
                if (outlinedTower != null) outlinedTower.Selected = true;
            }
#if UNITY_EDITOR || UNITY_STANDALONE
            UI.GetComponent<Canvas>().worldCamera = Camera.main;
            var mouseRaycaster = UI.GetComponent<UnityEngine.UI.GraphicRaycaster>();
            if (mouseRaycaster != null) mouseRaycaster.enabled = true;
#endif
            RefreshChapterButtons();
        }
    }

    void RefreshChapterButtons()
    {
        bool canEdit = Time.timeScale > 0 && LevelStatus.CanUpgrade;
        var tower = SelectedTower;
        if (tower == null || !canEdit) { CloseUpgradeMenu(); return; }
        RefreshSelection();
        UpgradeButtonUI.SetActive(tower.Level < tower.MaxLevel);
        UpgradeButtonUI.GetComponent<UnityEngine.UI.Button>().interactable = LevelStatus.Money >= tower.UpgradeCost;
        DowngradeButtonUI.SetActive(LevelStatus.CanRefund && tower.Refund > 0);
    }

    private void SelectTurret(TurretLevel turret)
    {
        _turretLevel = turret;
        if (_turretLevel == null)
        {
            CloseUpgradeMenu();
            return;
        }

        Transform turretRoot = _turretLevel.transform;
        configuredSlot = turretRoot.GetComponent<CuteDefense.Runtime.TowerSlotBinding>();
        _turretShoot = turretRoot.GetComponent<TurretShoot>();
        _turrentAoe = turretRoot.GetComponent<TurrentAOE>();
        _turretThrowStone = turretRoot.GetComponent<TurretThrowStone>();
        _turretLazer = turretRoot.GetComponent<TurretLazer>();

        if (_turretShoot != null) _turretTag = "Shoot";
        else if (_turrentAoe != null) _turretTag = "AOE";
        else if (_turretThrowStone != null) _turretTag = "ThrowStone";
        else if (_turretLazer != null) _turretTag = "Lazer";
        else
        {
            CloseUpgradeMenu();
            return;
        }

        AudioManager.Instance?.PlaySFX(turretSelected);
        UI.SetActive(true);
        PlaceUpgradeMenu(turretRoot);
        _curlevel = _turretLevel.currentLevel;
        RefreshSelection();

    }

    private void PlaceUpgradeMenu(Transform turret)
    {
        var level = TabletopLevel.Instance;
        if (level == null || (!chapterSelection && level.manipulation == null) || Camera.main == null) return;
        var rect = UI.transform as RectTransform;
        var towardPlayer = Vector3.ProjectOnPlane(Camera.main.transform.position - turret.position, Vector3.up).normalized;
        if (towardPlayer.sqrMagnitude < .01f) towardPlayer = -Camera.main.transform.forward;
        // A compact panel in front of the selected tower; keep a physical size readable at every board scale.
        float width = .26f;
        float worldScale = width / rect.rect.width;
        var parentScale = rect.parent.lossyScale;
        rect.localScale = new Vector3(worldScale / parentScale.x, worldScale / parentScale.y, worldScale / parentScale.z);
        Vector3 anchor = turret.position;
        foreach (var renderer in turret.GetComponentsInChildren<Renderer>())
            if (renderer.enabled && renderer is MeshRenderer) anchor.y = Mathf.Max(anchor.y, renderer.bounds.max.y);
        rect.position = anchor + towardPlayer * .16f + Vector3.up * .06f;
        rect.rotation = Quaternion.LookRotation(rect.position - Camera.main.transform.position, Vector3.up);
    }

    private void UpLevel()
    {
        AudioManager.Instance.PlaySFX(turretLevelUp);
        Debug.Log("UP");
        _turretLevel.currentLevel++;
        _curlevel++;
        if (_turretShoot != null)
        {
            _turretShoot.coolDown -= shoot_CD;
            _turretShoot.turnSpeed += shoot_turnSpeed;
        }
        if (_turrentAoe != null)
        {
            _turrentAoe.damage += aoe_Damage;
            _turrentAoe.coolDown -= aoe_CD;
            _turrentAoe.slowTime += aoe_SlowDownTime;
        }
        if (_turretThrowStone != null)
        {
            _turretThrowStone.coolDown -= stone_CD;
        }
        if (_turretLazer != null)
        {
            _turretLazer.burnDamage += lazer_BurnDamage;
            _turretLazer.burnDuration += lazer_BuranDuration;
            _turretLazer.burnWait -= lazer_CD;
        }
    }

    private void DownLevel()
    {
        AudioManager.Instance.PlaySFX(turretLevelDown);
        Debug.Log("DOWN");
        _turretLevel.currentLevel--;
        _curlevel--;
        if (_turretShoot != null)
        {
            _turretShoot.coolDown += shoot_CD;
            _turretShoot.turnSpeed -= shoot_turnSpeed;
        }
        if (_turrentAoe != null)
        {
            _turrentAoe.damage -= aoe_Damage;
            _turrentAoe.coolDown += aoe_CD;
            _turrentAoe.slowTime -= aoe_SlowDownTime;
        }
        if (_turretThrowStone != null)
        {
            _turretThrowStone.coolDown += stone_CD;
        }
        if (_turretLazer != null)
        {
            _turretLazer.burnDamage -= lazer_BurnDamage;
            _turretLazer.burnDuration -= lazer_BuranDuration;
            _turretLazer.burnWait += lazer_CD;
        }
    }

    public void CloseUpgradeMenu()
    {
        if (outlinedTower != null) outlinedTower.Selected = false;
        outlinedTower = null;
        UI.SetActive(false);
    }
}
