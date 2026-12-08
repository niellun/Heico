namespace Heico.Core.Common;

public sealed class SlotTable<T> where T : class
{
    public SlotTable(int capacity)
    {
        _slots = new T?[capacity];
    }

    public int Count => Volatile.Read(ref _count);

    public int TryAdd(T item)
    {
        if (Interlocked.Increment(ref _count) > _slots.Length)
        {
            Interlocked.Decrement(ref _count);
            return -1;
        }

        var start = Volatile.Read(ref _next);
        for (var i = 0; ; i++)
        {
            var index = (start + i) % _slots.Length;
            if (Interlocked.CompareExchange(ref _slots[index], item, null) == null)
            {
                Volatile.Write(ref _next, (index + 1) % _slots.Length);
                return index;
            }
        }
    }

    public void Remove(int index, T item)
    {
        if (Interlocked.CompareExchange(ref _slots[index], null, item) == item)
            Interlocked.Decrement(ref _count);
    }

    private readonly T?[] _slots;

    private int _count;

    private int _next;
}
