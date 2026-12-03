namespace OrderManagement.Exceptions;

public static class ErrorCodes
{
    public static class Common
    {
        public const int ValidationFailed = 40000;
        public const int UpstreamUnavailable = 50200; //service khác lỗi/không gọi được -> 502
    }

    public static class Order
    {
        public const int NotFound    = 40400;
        public const int NotEditable = 40900;
    }

    public static class Customer
    {
        public const int NotFound = 40403;
    }

    public static class Product
    {
        public const int NotFound          = 40401;
        public const int InsufficientStock = 40001;
    }

    public static class OrderDetail
    {
        public const int NotFound        = 40402;
        public const int DuplicateItem   = 40002;
        public const int InvalidDiscount = 40003;
        public const int BulkItemsInvalid = 40004;
    }
}
