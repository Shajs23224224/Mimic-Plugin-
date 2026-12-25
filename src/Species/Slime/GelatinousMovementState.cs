namespace Mimic.Species.Slime;

/// <summary>Transient movement/shape data; never persisted between sessions.</summary>
public sealed class GelatinousMovementState
{
    public bool JumpWasHeld { get; set; }
    public bool WasGrounded { get; set; }
    public int JumpCooldownTicks { get; set; }
    public int LandingTicks { get; set; }
    public float Squash { get; set; }
    public float Stretch { get; set; }
    public bool OriginalNoFallDamage { get; set; }
    public bool CapturedOriginalFlags { get; set; }
}
