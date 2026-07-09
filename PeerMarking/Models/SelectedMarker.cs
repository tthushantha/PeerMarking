using System;
using System.Collections.Generic;

namespace PeerMarking.Models;

public partial class SelectedMarker
{
    public int MarkerId { get; set; }

    public int SessionId { get; set; }

    public int StudentId { get; set; }

    public string TempUsername { get; set; } = null!;

    public string TempPassword { get; set; } = null!;

    public bool IsUsed { get; set; }

    public DateTime AssignedAt { get; set; }

    public DateTime? UsedAt { get; set; }

    public virtual PresentationSession Session { get; set; } = null!;

    public virtual Student Student { get; set; } = null!;
}
