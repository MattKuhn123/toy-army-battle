using ToyArmy.Rules;
using UnityEngine;

namespace ToyArmy.Game
{
    public enum FlagHolder { Nobody, Green, Tan }

    /// <summary>A flag to fight over. Its name in the Hierarchy is the name players see.</summary>
    public sealed class FlagPiece : MapPiece
    {
        [Tooltip("Who holds the flag when the battle starts.")]
        public FlagHolder Holder;
        [Tooltip("Points per turn at the start. 0 takes the usual value from the battle numbers.")]
        public int Value;

        public Side? Owner => Holder == FlagHolder.Nobody ? (Side?)null : Holder == FlagHolder.Green ? Side.Green : Side.Tan;

        static readonly Color Pole = new Color(0.25f, 0.2f, 0.16f);
        static readonly Color Neutral = new Color(0.92f, 0.9f, 0.84f);
        static readonly Color Green = new Color(0.25f, 0.42f, 0.2f);
        static readonly Color Tan = new Color(0.80f, 0.62f, 0.36f);
        MeshRenderer look;

        protected override void ShowSetup() => Show(Owner);

        /// <summary>A pole at the back of the hex, so it stays in sight behind a unit.</summary>
        public void Show(Side? owner)
        {
            if (look == null)
            {
                var o = new GameObject("flag") { hideFlags = HideFlags.HideAndDontSave };
                o.transform.SetParent(transform, false);
                o.AddComponent<MeshFilter>();
                look = o.AddComponent<MeshRenderer>();
                look.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave };
            }
            Color cloth = owner == null ? Neutral : owner == Side.Green ? Green : Tan;
            var filter = look.GetComponent<MeshFilter>();
            if (filter.sharedMesh != null) DestroyImmediate(filter.sharedMesh);
            filter.sharedMesh = new Mesh
            {
                hideFlags = HideFlags.DontSave,
                vertices = new[]
                {
                    new Vector3(-0.09f, 1.3f), new Vector3(-0.09f, 6f), new Vector3(0.09f, 6f), new Vector3(0.09f, 1.3f),
                    new Vector3(0.09f, 4.3f), new Vector3(0.09f, 5.9f), new Vector3(2.5f, 5.5f), new Vector3(2.5f, 4.1f)
                },
                colors = new[] { Pole, Pole, Pole, Pole, cloth, cloth, cloth * 0.9f + new Color(0, 0, 0, 0.1f), cloth * 0.9f + new Color(0, 0, 0, 0.1f) },
                triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 }
            };
            look.sortingOrder = -Mathf.RoundToInt((transform.position.y + 1.3f) * 100);
        }

        void OnDisable()
        {
            if (look == null) return;
            DestroyImmediate(look.GetComponent<MeshFilter>().sharedMesh);
            DestroyImmediate(look.sharedMaterial);
            DestroyImmediate(look.gameObject);
        }
    }
}
