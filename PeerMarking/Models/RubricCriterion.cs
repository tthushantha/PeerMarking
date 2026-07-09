using System;
using System.Collections.Generic;

namespace PeerMarking.Models;

public partial class RubricCriterion
{
    public int CriteriaId { get; set; }

    public int RubricId { get; set; }

    public string CriteriaName { get; set; } = null!;

    public int MaxScore { get; set; }

    public string? Description { get; set; }

    public int SortOrder { get; set; }

    public virtual ICollection<Mark> Marks { get; set; } = new List<Mark>();

    public virtual Rubric Rubric { get; set; } = null!;
}
