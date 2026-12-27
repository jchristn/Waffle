namespace Waffle.Generators.Reasoning.Story
{
    /// <summary>
    /// One event of a story. StoryEventEnum says what the numbers mean.
    /// </summary>
    internal sealed class StoryEvent
    {
        internal StoryEventEnum Kind { get; }

        internal int Day { get; }

        internal int Count { get; }

        internal int Size { get; }

        internal int Money { get; }

        internal StoryEvent(StoryEventEnum kind, int day, int count, int size, int money)
        {
            Kind = Guard.Defined(kind);
            Day = Guard.AtLeastZero(day);
            Count = Guard.AtLeastZero(count);
            Size = Guard.AtLeastZero(size);
            Money = Guard.AtLeastZero(money);
        }

        internal StoryEvent With(int count)
        {
            return new StoryEvent(Kind, Day, count, Size, Money);
        }
    }
}
