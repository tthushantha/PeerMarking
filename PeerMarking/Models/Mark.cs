using System;
using System.Collections.Generic;

namespace PeerMarking.Models;

public partial class Mark
{
    public int MarkId { get; set; }

    public int SessionId { get; set; }

    public int CriteriaId { get; set; }

    public int MarkedBy { get; set; }

    public string MarkerType { get; set; } = null!;

    public int Score { get; set; }

    public string? Comments { get; set; }

    public DateTime SubmittedAt { get; set; }

    public int StudentId { get; set; }

    public virtual Student Student { get; set; } = null!;

    public virtual RubricCriterion Criteria { get; set; } = null!;

    public virtual PresentationSession Session { get; set; } = null!;
}