using System;
using System.Collections.Generic;

namespace PeerMarking.Models;

public partial class LecturerAuth
{
    public int AuthId { get; set; }

    public int LecturerId { get; set; }

    public string Username { get; set; } = null!;

    public string PasswordHash { get; set; } = null!;

    public bool IsActive { get; set; }

    public int FailedLogins { get; set; }

    public DateTime? LockedUntil { get; set; }

    public DateTime? LastLoginAt { get; set; }

    public DateTime? PasswordChangedAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual Lecturer Lecturer { get; set; } = null!;
}
