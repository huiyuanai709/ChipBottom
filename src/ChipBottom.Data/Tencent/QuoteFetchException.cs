namespace ChipBottom.Data.Tencent;

public sealed class QuoteFetchException : Exception
{
    public QuoteFetchException(string message) : base(message)
    {
    }

    public QuoteFetchException(string message, Exception inner) : base(message, inner)
    {
    }
}
