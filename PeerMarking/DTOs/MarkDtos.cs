namespace PeerMarking.DTOs
{
    public class MarkDtos
    {
    }
    //public class SubmitMarkRequest
    //{
    //    public int SessionId { get; set; }

    //    // Student being evaluated
    //    public int StudentId { get; set; }

    //    public int CriteriaId { get; set; }

    //    public int Score { get; set; }

    //    public string? Comments { get; set; }
    //}

    public class SubmitMarksRequest
    {
        public int SessionId { get; set; }

        public int StudentId { get; set; }

        public List<MarkItemRequest> Marks { get; set; } = new();
    }

    public class MarkItemRequest
    {
        public int CriteriaId { get; set; }

        public int Score { get; set; }

        public string? Comments { get; set; }
    }

    public class UpdateMarkRequest
    {
        public int Score { get; set; }
        public string? Comments { get; set; }
    }
}
