using System;
using System.Collections.Generic;

namespace PeerMarking.Models;

public partial class PresentationSession
{
    public int SessionId { get; set; }

    public int BatchId { get; set; }

    public int RubricId { get; set; }

    public int LecturerId { get; set; }

    public DateOnly SessionDate { get; set; }

    public int MarkerCount { get; set; }

    public virtual Batch Batch { get; set; } = null!;

    public virtual Lecturer Lecturer { get; set; } = null!;

    public virtual ICollection<Mark> Marks { get; set; } = new List<Mark>();

    public virtual Rubric Rubric { get; set; } = null!;

    public virtual ICollection<SelectedMarker> SelectedMarkers { get; set; } = new List<SelectedMarker>();
}
