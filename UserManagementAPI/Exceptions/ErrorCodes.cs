namespace UserManagementAPI.Exceptions;

// code / 100 = HTTP status (xem AppException.StatusCode)
public static class ErrorCodes
{
    public static class Common
    {
        public const int ValidationFailed = 40000;
        public const int UpstreamUnavailable = 50200;
    }

    public static class User
    {
        public const int NotFound = 40400;
    }
}
