using System.IO;
using ToyArmy.Game;
using UnityEditor;
using UnityEngine;

namespace ToyArmy.EditorTools
{
    /// <summary>
    /// Changes what the soldiers look like, also the ones riding in and working the vehicles. Both sets have the same file names and frames, so they simply trade places:
    /// the one in use sits in Resources, and the other waits outside Resources, where it doesn't make the web version bigger.
    /// </summary>
    public static class SoldierLook
    {
        const string InUse = "Assets/Resources/toy_army/half_size";
        public const string Waiting = "Assets/Other soldiers";
        const string Plastic = "Plastic", Crested = "Crested";

        [MenuItem("Toy Army/Soldiers/Plastic army men")] static void UsePlastic() => Use(Plastic, Crested);
        [MenuItem("Toy Army/Soldiers/Crested soldiers")] static void UseCrested() => Use(Crested, Plastic);
        [MenuItem("Toy Army/Soldiers/Plastic army men", true)] static bool CanUsePlastic() => CanUse(Plastic, "Plastic army men");
        [MenuItem("Toy Army/Soldiers/Crested soldiers", true)] static bool CanUseCrested() => CanUse(Crested, "Crested soldiers");

        static bool IsWaiting(string look) => AssetDatabase.IsValidFolder($"{Waiting}/{look}");

        static bool CanUse(string look, string label)
        {
            Menu.SetChecked("Toy Army/Soldiers/" + label, !IsWaiting(look));
            return IsWaiting(look) && !Application.isPlaying;
        }

        static void Use(string look, string now)
        {
            Move(InUse, $"{Waiting}/{now}");
            Move($"{Waiting}/{look}", InUse);
            // Forget the old pictures, and have the units in the Scene view drawn again.
            SpriteLibrary.Forget();
            EditorUtility.RequestScriptReload();
        }

        static void Move(string from, string to)
        {
            string problem = AssetDatabase.MoveAsset(from, to);
            if (problem != "") throw new IOException($"Couldn't move {from}: {problem}");
        }
    }
}
