using System;
using System.Collections.Generic;

namespace PeerMarking.Models;

public partial class Student
{
    public int StudentId { get; set; }

    public string FirstName { get; set; } = null!;

    public string LastName { get; set; } = null!;

    public string Email { get; set; } = null!;

    public int BatchId { get; set; }

    public DateTime ImportedAt { get; set; }

    public virtual Batch Batch { get; set; } = null!;

    public virtual ICollection<SelectedMarker> SelectedMarkers { get; set; } = new List<SelectedMarker>();
}
