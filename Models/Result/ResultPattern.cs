namespace Portifolio.Models.Result
{
    public class ResultPattern
    {
        public bool IsSuccess { get; private set; }
        public string ErrorMessage { get; private set; } = string.Empty;

        public static ResultPattern Success() => new() { IsSuccess = true };
        public static ResultPattern Failure(string message) => new() { IsSuccess = false, ErrorMessage = message };
    }
}
