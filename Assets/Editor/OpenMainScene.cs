using UnityEditor;
using UnityEditor.SceneManagement;

namespace AnimalHomes.EditorTools
{
    /// <summary>Opens Main.unity when the editor starts on an empty, unsaved scene.</summary>
    [InitializeOnLoad]
    static class OpenMainScene
    {
        static OpenMainScene()
        {
            EditorApplication.delayCall += () =>
            {
                if (UnityEngine.Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
                var s = EditorSceneManager.GetActiveScene();
                if (string.IsNullOrEmpty(s.path) && System.IO.File.Exists("Assets/Scenes/Main.unity"))
                    EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            };
        }
    }
}
