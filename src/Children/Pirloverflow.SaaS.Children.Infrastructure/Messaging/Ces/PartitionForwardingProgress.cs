namespace Pirloverflow.SaaS.Children.Infrastructure.Messaging.Ces;

public sealed class PartitionForwardingProgress
{
    private readonly SortedSet<long> _resolved = [];
    private long? _lastSafeSequenceNumber;

    public long? LastSafeSequenceNumber => _lastSafeSequenceNumber;

    public void Receive(long sequenceNumber)
    {
        if (sequenceNumber < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sequenceNumber));
        }

        if (_lastSafeSequenceNumber is { } safe && sequenceNumber <= safe)
        {
            return;
        }

        if (_resolved.Contains(sequenceNumber))
        {
            return;
        }

        if (_lastSafeSequenceNumber is null)
        {
            _lastSafeSequenceNumber = sequenceNumber - 1;
        }
    }

    public long? ResolveContiguousThrough(long sequenceNumber)
    {
        if (sequenceNumber < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sequenceNumber));
        }

        if (_lastSafeSequenceNumber is null)
        {
            _lastSafeSequenceNumber = sequenceNumber - 1;
        }

        if (sequenceNumber <= _lastSafeSequenceNumber)
        {
            return _lastSafeSequenceNumber;
        }

        _resolved.Add(sequenceNumber);
        while (_resolved.Remove(_lastSafeSequenceNumber.Value + 1))
        {
            _lastSafeSequenceNumber++;
        }

        return _lastSafeSequenceNumber;
    }
}
