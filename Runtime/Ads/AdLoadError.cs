namespace com.Plapamaru.Shared.Ads
{
    public readonly struct AdLoadError
    {
        public AdLoadError(string format, int code, string message)
        {
            Format = format;
            Code = code;
            Message = message;
        }

        public string Format { get; }
        public int Code { get; }
        public string Message { get; }
    }
}
