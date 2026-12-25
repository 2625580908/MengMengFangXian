// Historical/developer-only tool: intentionally has no MenuItem registration.
// See Docs/Engineering/Editor-Tools.md before invoking it.
using UnityEngine;
using UnityEditor;

namespace CuteDefense.CampaignArt.Editor
{
    public static class CampaignArtMenu
    {
        static void Forest(){Debug.Log(CampaignArtBuilder.BuildLevel12());Debug.Log(CampaignArtBuilder.ValidateLevel12());}
        static void Desert(){Debug.Log(CampaignArtBuilder.BuildDesertSample());Debug.Log(CampaignArtBuilder.ValidateScene("CH02_01","GlazedCanals"));}
        static void Moon(){Debug.Log(CampaignArtBuilder.BuildMoonSample());Debug.Log(CampaignArtBuilder.ValidateScene("CH03_02","MoonGalleries"));}
        static void Volcano(){Debug.Log(CampaignArtBuilder.BuildVolcanoSample());Debug.Log(CampaignArtBuilder.ValidateScene("CH04_01","BasaltFort"));}
        static bool CanBuild()=>!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling;
    }
}
