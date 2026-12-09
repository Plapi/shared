namespace com.Plapamaru.Shared.Ads
{
    public readonly struct AdImpression
    {
        public AdImpression(string network, string format, double revenue, string precision, string country)
        {
            Network = network;
            Format = format;
            Revenue = revenue;
            Precision = precision;
            Country = country;
        }

        public string Network { get; }
        public string Format { get; }
        public double Revenue { get; }
        public string Precision { get; }
        public string Country { get; }
    }
}
