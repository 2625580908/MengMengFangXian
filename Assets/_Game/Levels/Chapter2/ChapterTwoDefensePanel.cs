using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CuteDefense.Chapter2
{
    public sealed class ChapterTwoDefensePanel : MonoBehaviour
    {
        public Button upgrade,refund,close;
        public TMP_Text cost,credit,rank;
        public ChapterTwoDefense Selected{get;private set;}
        void Awake()
        {
            upgrade.onClick.AddListener(()=>Change(true));refund.onClick.AddListener(()=>Change(false));
            close.onClick.AddListener(Close);
        }
        public void Open(ChapterTwoDefense tower)
        {
            if(!LevelStatus.CanUpgrade || Time.timeScale<=0)return;
            if(Selected)Selected.outline.Selected=false;
            Selected=tower;tower.outline.Selected=true;gameObject.SetActive(true);transform.SetAsLastSibling();
            AudioManager.Instance?.PlaySFX("OpenLevelUI");Refresh();
        }
        void Change(bool up){if(Selected)Selected.ChangeLevel(up);Refresh();}
        public void Close(){if(Selected)Selected.outline.Selected=false;Selected=null;gameObject.SetActive(false);}
        void Refresh()
        {
            if(!Selected || !LevelStatus.CanUpgrade || Time.timeScale<=0){Close();return;}
            rank.text=$"Lv.{Selected.Level} / 3";
            cost.text=Selected.Level<3?$"-{Selected.Price}":"MAX";
            credit.text=$"+{Selected.Refund}";
            upgrade.interactable=Selected.Level<3 && LevelStatus.Money>=Selected.Price;
            refund.gameObject.SetActive(Selected.Level>1 && LevelStatus.CanRefund);
        }
        void Update()=>Refresh();
    }
}
