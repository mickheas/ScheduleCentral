namespace ScheduleCentral.Models
{
    public class ErrorViewModel
    {
        public int StatusCode { get; set; } = 500;
        public string ErrorTitle { get; set; } = "Error";
        public string ErrorMessage { get; set; } = "An error occurred while processing your request.";
        public string? RequestId { get; set; }

        public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
    }
}
