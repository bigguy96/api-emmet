namespace SampleApi.Subscriptions;

public sealed class SubscriptionStore
{
    private readonly object _gate = new();
    private readonly Dictionary<int, WeatherSubscription> _subscriptions = new()
    {
        [1] = new(1, "Morning forecast", "toronto", false, new(true, true)),
        [2] = new(2, "Coastal alerts", "vancouver", true, new(false, true))
    };
    private int _nextId = 3;

    public WeatherSubscription[] List()
    {
        lock (_gate)
        {
            return _subscriptions.Values.OrderBy(subscription => subscription.Id).ToArray();
        }
    }

    public WeatherSubscription? Find(int id)
    {
        lock (_gate)
        {
            return _subscriptions.GetValueOrDefault(id);
        }
    }

    public WeatherSubscription Add(string name, string locationId)
    {
        lock (_gate)
        {
            var subscription = new WeatherSubscription(_nextId++, name, locationId, false, new(true, true));
            _subscriptions.Add(subscription.Id, subscription);
            return subscription;
        }
    }

    public WeatherSubscription? Update(int id, Func<WeatherSubscription, WeatherSubscription> update)
    {
        lock (_gate)
        {
            if (!_subscriptions.TryGetValue(id, out var subscription))
            {
                return null;
            }

            var updated = update(subscription);
            _subscriptions[id] = updated;
            return updated;
        }
    }

    public bool Remove(int id)
    {
        lock (_gate)
        {
            return _subscriptions.Remove(id);
        }
    }
}
