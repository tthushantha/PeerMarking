using System;
using System.Collections.Generic;

namespace PeerMarking.Models;

public partial class Batch
{
    public int BatchId { get; set; }

    public string BatchName { get; set; } = null!;

    public int TotalStudents { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual ICollection<PresentationSession> PresentationSessions { get; set; } = new List<PresentationSession>();

    public virtual ICollection<Student> Students { get; set; } = new List<Student>();
}
