using System;
using System.Collections.Generic;

namespace PeerMarking.Models;

public partial class Lecturer
{
    public int LecturerId { get; set; }

    public string FirstName { get; set; } = null!;

    public string LastName { get; set; } = null!;

    public string Email { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public bool IsActive { get; set; }

    public virtual LecturerAuth? LecturerAuth { get; set; }

    public virtual ICollection<PresentationSession> PresentationSessions { get; set; } = new List<PresentationSession>();

    public virtual ICollection<Rubric> Rubrics { get; set; } = new List<Rubric>();
}
