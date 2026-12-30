using System.IO;
using System.Linq;
using ToyArmy.Game;
using ToyArmy.Rules;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ToyArmy.EditorTools
{
    /// <summary>
    /// Takes pictures of the art check without anyone at the keyboard:
    /// Unity.exe -batchmode -quit -projectPath . -executeMethod ToyArmy.EditorTools.ArtCheckPictures.Take
    /// (without -nographics, which would leave nothing to draw with).
    /// </summary>
    public static class ArtCheckPictures
    {
        [MenuItem("Toy Army/Take art check pictures")]
        public static void Take()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Directory.CreateDirectory("Screenshots");
            ArtCheck check = ArtCheck.Create(false);
            Unit soldiers = check.Battle.Units.First(u => u.Side == Side.Green && u.Type.Id == "assault");
            Unit gun = check.Battle.Units.First(u => u.Side == Side.Green && u.Type.Id == "siege_gun");

            check.Select(soldiers);
            Save(check, "1_selected");

            check.MoveTo(soldiers, Hex.FromColumnRow(4, 3));
            check.Group(soldiers).Advance(0.9f);
            Save(check, "2_running");
            Finish(check.Group(soldiers));

            check.Battle.ChangeFormation(soldiers);
            check.Group(soldiers).Refresh();
            check.FireAt(soldiers, Hex.FromColumnRow(6, 4));
            check.Group(soldiers).Advance(0.05f);
            Save(check, "3_soldiers_firing");
            Finish(check.Group(soldiers));

            check.Battle.ChangeFormation(gun);
            check.Group(gun).Refresh();
            check.FireAt(gun, Hex.FromColumnRow(6, 4));
            check.Group(gun).Advance(0.1f);
            Save(check, "4_gun_firing");
            Debug.Log("Art check pictures saved in " + Path.GetFullPath("Screenshots"));
        }

        static void Finish(UnitGroup g)
        {
            for (int i = 0; i < 2000 && g.Busy; i++) g.Advance(0.05f);
        }

        static void Save(ArtCheck check, string name)
        {
            const int width = 1600, height = 900;
            var target = new RenderTexture(width, height, 24);
            check.Camera.aspect = (float)width / height;
            check.Camera.targetTexture = target;
            check.Camera.Render();
            RenderTexture.active = target;
            var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            picture.Apply();
            File.WriteAllBytes($"Screenshots/{name}.png", picture.EncodeToPNG());
            RenderTexture.active = null;
            check.Camera.targetTexture = null;
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(picture);
        }
    }
}
