using System;
using System.Collections.Generic;

namespace PeerMarking.Models;

public partial class Rubric
{
    public int RubricId { get; set; }

    public string RubricName { get; set; } = null!;

    public int CreatedBy { get; set; }

    public DateOnly CreatedDate { get; set; }

    public virtual Lecturer CreatedByNavigation { get; set; } = null!;

    public virtual ICollection<PresentationSession> PresentationSessions { get; set; } = new List<PresentationSession>();

    public virtual ICollection<RubricCriterion> RubricCriteria { get; set; } = new List<RubricCriterion>();
}
