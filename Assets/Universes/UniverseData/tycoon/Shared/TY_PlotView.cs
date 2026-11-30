using TMPro;
using UnityEngine;

namespace Universes.UniverseData.tycoon {
    /// <summary>Authored plot base: the parts clients relabel or toggle as the plot changes hands.</summary>
    public sealed class TY_PlotView : MonoBehaviour {
        [Tooltip("The owner's name on the gate board, facing the plaza.")]
        public TMP_Text ownerLabel;
        [Tooltip("The same name on the board's inner face, read from inside the plot.")]
        public TMP_Text ownerLabelInside;
        [Tooltip("Shown while the plot is free.")]
        public GameObject claimPad;
        [Tooltip("Bought items and buttons are spawned under this.")]
        public Transform itemRoot;
        [Tooltip("The conveyor belt; clients scroll its texture while the plot is running.")]
        public Renderer belt;
    }
}
