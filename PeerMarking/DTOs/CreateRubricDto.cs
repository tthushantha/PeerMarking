namespace PeerMarking.DTOs
{

    // ── Create Rubric ─────────────────────────────────────────────────────
    public class CreateRubricDto
    {
        public string RubricName { get; set; } = string.Empty;

        // Criteria are optional on creation — can be added later
        public List<CreateCriteriaDto>? Criteria { get; set; }
    }

    // ── Update Rubric ─────────────────────────────────────────────────────
    public class UpdateRubricDto
    {
        public string RubricName { get; set; } = string.Empty;
    }

    // ── Create Criteria ───────────────────────────────────────────────────
    public class CreateCriteriaDto
    {
        public string CriteriaName { get; set; } = string.Empty;
        public int MaxScore { get; set; }
        public string? Description { get; set; }
    }

    // ── Update Criteria ───────────────────────────────────────────────────
    public class UpdateCriteriaDto
    {
        public string? CriteriaName { get; set; }
        public int? MaxScore { get; set; }
        public string? Description { get; set; }
        public int? SortOrder { get; set; }
    }

}
