using System.IO;
using ToyArmy.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ToyArmy.EditorTools
{
    public static class BattleTools
    {
        public const string FirstBattle = "Assets/Battles/First battle.unity";

        [MenuItem("Toy Army/Open first battle")]
        static void Open()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(FirstBattle);
        }

        /// <summary>Says whether the battle in the open scene can be played, and what is wrong if not.</summary>
        [MenuItem("Toy Army/Check this battle")]
        static void Check()
        {
            BattleSetup setup = BattleSetup.Read(SceneManager.GetActiveScene(), 1);
            foreach (string p in setup.Problems) Debug.LogError(p);
            EditorUtility.DisplayDialog("Check this battle", setup.Problems.Count == 0
                ? $"Ready to play: {setup.Units.Count} units and {setup.Flags.Count} flags." : string.Join("\n", setup.Problems), "OK");
        }

        /// <summary>
        /// Checks the first battle and takes a picture of it as it looks without pressing Play:
        /// Unity.exe -batchmode -quit -projectPath . -executeMethod ToyArmy.EditorTools.BattleTools.CheckAndPicture
        /// (without -nographics, which would leave nothing to draw with).
        /// </summary>
        public static void CheckAndPicture()
        {
            Scene scene = EditorSceneManager.OpenScene(FirstBattle);
            Require(scene);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Board b in root.GetComponentsInChildren<Board>()) b.Redraw();
                // In batch mode nothing asks the pieces to draw, so do what their Update does.
                foreach (MapPiece p in root.GetComponentsInChildren<MapPiece>()) p.SendMessage("Update");
            }
            Directory.CreateDirectory("Screenshots");
            Camera camera = Object.FindAnyObjectByType<Camera>();
            camera.orthographicSize = 42;
            camera.transform.position = new Vector3(72, -34, -10);
            const int width = 1800, height = 1010;
            var target = new RenderTexture(width, height, 24);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            picture.Apply();
            File.WriteAllBytes("Screenshots/scene_without_play.png", picture.EncodeToPNG());
            RenderTexture.active = null;
            camera.targetTexture = null;
            Debug.Log("Battle checked, picture saved in " + Path.GetFullPath("Screenshots"));
        }

        /// <summary>Stops a build of a battle that can't be played.</summary>
        public static void Require(Scene scene)
        {
            BattleSetup setup = BattleSetup.Read(scene, 1);
            if (setup.Problems.Count > 0) throw new System.Exception($"{scene.name} can't be played:\n" + string.Join("\n", setup.Problems));
        }
    }
}
