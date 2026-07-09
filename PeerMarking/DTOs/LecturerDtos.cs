namespace PeerMarking.DTOs
{
    public class LecturerDtos
    {
    }
    public class CreateLecturerDto
    {
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }

    public class UpdateLecturerDto
    {
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public string? Email { get; set; }
    }

    public class UpdateLecturerStatusDto
    {
        public bool IsActive { get; set; }
    }
}
