namespace PeerMarking.DTOs
{
    public class SessionDtos
    {
    }

    // ── Create Session ────────────────────────────────────────────────────
    public class CreateSessionDto
    {
        public int BatchId { get; set; }
        public int RubricId { get; set; }
        public DateOnly SessionDate { get; set; }
    }

    // ── Update Session ────────────────────────────────────────────────────
    public class UpdateSessionDto
    {
        // Both fields are optional — send only what you want to update
        public DateOnly? SessionDate { get; set; }
        public int? RubricId { get; set; }
    }

}
