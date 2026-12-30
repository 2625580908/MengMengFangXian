using UnityEngine;

namespace CuteDefense.Chapter2
{
    // Use the active tower's own firing component, not its large range trigger.
    public sealed class ChapterTwoDefense : MonoBehaviour
    {
        public BoxCollider touch;
        public BoxCollider[] bodies;
        public TabletopTarget outline;
        TurretLevel level;
        TurretShoot shot;
        TurrentAOE area;
        TurretLazer laser;
        TurretThrowStone stone;
        float interval;
        int baseDamage;
        public int Level=>level.currentLevel;
        public int Price=>Level==1?100:150;
        public int Refund=>Level==3?150:100;
        public bool Hit(Ray ray,float limit,out RaycastHit hit)
        {
            hit=default;
            foreach(var c in bodies)if(c.Raycast(ray,out var h,limit)){hit=h;limit=h.distance;}
            return hit.collider!=null;
        }
        void Awake()
        {
            level=GetComponent<TurretLevel>();shot=GetComponent<TurretShoot>();area=GetComponent<TurrentAOE>();
            laser=GetComponent<TurretLazer>();stone=GetComponent<TurretThrowStone>();
            interval=shot?shot.coolDown:area?area.coolDown:laser?laser.burnWait:stone.coolDown;
            baseDamage=area?area.damage:laser?laser.burnDamage:0;
        }
        public bool ChangeLevel(bool up)
        {
            if(Time.timeScale<=0 || !LevelStatus.CanUpgrade)return false;
            if(up)
            {
                if(Level>=3 || LevelStatus.Money<Price)return false;
                LevelStatus.Money-=Price;level.currentLevel++;
            }
            else
            {
                if(!LevelStatus.CanRefund || Level<=1)return false;
                LevelStatus.Money+=Refund;level.currentLevel--;
            }
            float rate=interval/(1+.35f*(Level-1));
            if(shot)shot.coolDown=rate;
            if(stone)stone.coolDown=rate;
            if(area){area.coolDown=rate;area.damage=baseDamage+Level-1;}
            if(laser){laser.burnWait=rate;laser.burnDamage=baseDamage+Level-1;}
            AudioManager.Instance?.PlaySFX(up?"Upgrade_2":"Downgrade");
            GameEvents.Instance.UpdateDisplay();return true;
        }
    }
}
