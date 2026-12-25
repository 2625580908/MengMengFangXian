using UnityEngine;
namespace CuteDefense.LegacyRebuild
{
    public sealed class LegacyBeamView:MonoBehaviour
    {
        public Transform start,end;
        public void Sync(){if(start&&end){var line=GetComponent<LineRenderer>();line.SetPosition(0,start.position);line.SetPosition(1,end.position);}}
        void LateUpdate(){Sync();}
    }
}
