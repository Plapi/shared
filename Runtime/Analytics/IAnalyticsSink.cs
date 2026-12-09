using System.Collections.Generic;

namespace com.Plapamaru.Shared.Analytics
{
    public interface IAnalyticsSink
    {
        void Identify(string userId);
        void Track(string eventName, IReadOnlyDictionary<string, object> properties);
        void SetUser(IReadOnlyDictionary<string, object> properties);
        void Flush();
    }
}
