using UnityEngine;

namespace Universes.UniverseData.classic_horror.Client {
    /// <summary>
    /// The paper of one of Lily's drawings (<see cref="CH_StoryBooks.Lily"/>): every drawing shares one prefab, and the
    /// presenter shows the right picture on it for the piece that lies out tonight.
    /// </summary>
    public sealed class CH_DrawingSheet : MonoBehaviour {
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

        [Tooltip("The sheet the picture is drawn on.")]
        [SerializeField] Renderer sheet;
        [Tooltip("One picture per drawing, in the book's order.")]
        [SerializeField] Texture2D[] pictures = new Texture2D[0];

        public int PictureCount => pictures.Length;

        /// <summary>Shows drawing <paramref name="page"/>; an index the prefab has no picture for keeps the material's own.</summary>
        public void Show(int page) {
            if (sheet == null || page < 0 || page >= pictures.Length || pictures[page] == null) {
                Debug.LogWarning($"[Drowned Choir] {name} has no picture for drawing {page}; rebuild the item prefabs.");
                return;
            }
            var block = new MaterialPropertyBlock();
            sheet.GetPropertyBlock(block);
            block.SetTexture(BaseMap, pictures[page]);
            sheet.SetPropertyBlock(block);
        }

#if UNITY_EDITOR
        /// <summary>Authoring: the sheet and its pictures (the item prefab builder sets them).</summary>
        public void Configure(Renderer sheetRenderer, Texture2D[] drawingPictures) {
            sheet = sheetRenderer;
            pictures = drawingPictures;
        }
#endif
    }
}
