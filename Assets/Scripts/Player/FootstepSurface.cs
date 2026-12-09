using UnityEngine;

namespace Bodycam.Player
{
    /// <summary>Material categories used by the footstep system.</summary>
    public enum SurfaceType
    {
        Concrete,
        Metal,
        Wood,
        Tiles,
        Gravel,
        Default
    }

    /// <summary>
    /// Optional marker component for level geometry. Add it to floors, ramps,
    /// catwalks, etc. and choose their surface type. FootstepSystem also works
    /// without it by falling back to its default clip set.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FootstepSurface : MonoBehaviour
    {
        [SerializeField] private SurfaceType surfaceType = SurfaceType.Concrete;

        public SurfaceType SurfaceType => surfaceType;
    }
}
