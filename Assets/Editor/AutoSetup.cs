using UnityEditor;
using UnityEngine;

namespace AnimalHomes.EditorTools
{
    /// <summary>After every compile: import TMP essentials if missing, and clear a capture request stuck on an unknown command.</summary>
    [InitializeOnLoad]
    static class AutoSetup
    {
        static AutoSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                string st = SessionState.GetString("tt_capture_state", "");
                if (st == "play:tmp") { SessionState.EraseString("tt_capture_state"); Debug.Log("[AutoSetup] cleared stuck capture request"); }
                if (!System.IO.File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset")) SceneBuilder.ImportTmpEssentials();
            };
        }
    }
}
