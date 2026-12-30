using ToyArmy.Rules;
using UnityEngine;

namespace ToyArmy.Game
{
    /// <summary>A unit placed on the map: which kind, whose side, and how it starts the battle.</summary>
    [RequireComponent(typeof(UnitGroup))]
    public sealed class UnitPiece : MapPiece
    {
        [Tooltip("The numbers for this kind of unit. Double-click to open them.")]
        public UnitTypeAsset Type;
        public Side Side;
        [Tooltip("0 is the unit type's first formation (marching, mounted or moving), 1 the second.")]
        public int StartingFormation;
        public Direction Facing = Direction.UpRight;

        public UnitGroup Group => GetComponent<UnitGroup>();

        protected override void ShowSetup()
        {
            if (Type == null || Type.Rules.Formations.Length == 0) return;
            Group.Show(Type.Rules, Side, Mathf.Clamp(StartingFormation, 0, Type.Rules.Formations.Length - 1), Type.Rules.Men, Facing);
        }
    }
}
