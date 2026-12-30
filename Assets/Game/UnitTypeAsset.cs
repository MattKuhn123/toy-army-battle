using ToyArmy.Rules;
using UnityEngine;

namespace ToyArmy.Game
{
    /// <summary>The numbers of one kind of unit, to edit in the Inspector.</summary>
    [CreateAssetMenu(menuName = "Toy Army/Unit type", fileName = "New unit")]
    public sealed class UnitTypeAsset : ScriptableObject
    {
        public UnitType Rules = new UnitType();

        /// <summary>Goes up on every change in the Inspector, so units in the Scene view redraw.</summary>
        public static int Changes { get; private set; }
        void OnValidate() => Changes++;
    }
}
