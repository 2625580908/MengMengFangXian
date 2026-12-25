using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class LevelStatus //: MonoBehaviour 
{
    public static void ResetForLevel()
    {
        Die = false;
        _isIntro = false;
        _isMoneyInit = true;
        _lives = 20;
        _money = 400;
        _round = 0;
        TotalRound = 0;
        EnemyBaseList.Clear();
    }
    public static bool Die = false;
    public static bool CanRefund => !Die && StatusManager.Current != null
        && StatusManager.Current.Phase == LevelPhase.Preparing && EnemyBaseList.TrueForAll(enemy => enemy == null);
    public static bool CanUpgrade => !Die && StatusManager.Current != null
        && (StatusManager.Current.Phase == LevelPhase.Preparing || StatusManager.Current.Phase == LevelPhase.Combat);

    private static int _lives = 20;
    private static bool _isIntro = false;

    public static int Lives
    {
        get { return _lives; }

        set 
        {
            _lives = value;
            if(_lives <= 0)
            {
                _lives = 0;
                if (Die) return;
                Debug.LogWarning("Die!!!");
                Die = true;
                StatusManager.Current?.NotifyLost();
                GameEvents.Instance?.LoseTheGame();
            }
        }
    }

    private static int _money = 400;
    public static int Money
    {
        get { return _money; }

        set 
        {
            _money = value;
            if (_money >= 200 && !_isMoneyInit && !_isIntro && SceneManager.GetActiveScene().name == "Level_1_3")
            {
                GameEvents.Instance.UpdateIntro("upgradeIntro");
                _isIntro = true;
            }
            if (_money < 0)
            {
                _money = 0;
                Debug.LogWarning("Not enough money");
            }
        }
    }

    private static bool _isMoneyInit = false;
    public static bool MoneyInit
    {
        set 
        {
            _isMoneyInit = value;
        }
    }

    public static int TotalRound = 0;
    private static int _round = 0;
    public static int Round
    {
        get { return _round; }

        set
        {
            _round = value;
            if (_round >= TotalRound)
            {
                _round = TotalRound;
            }
        }
    }

    public static List<EnemyBase> EnemyBaseList = new List<EnemyBase>();


}
