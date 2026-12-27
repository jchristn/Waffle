namespace Waffle.Generators.Reasoning.Story
{
    using System.Collections.Generic;

    /// <summary>
    /// The things on the shelf and the money in the till of a shop while its events happen.
    /// </summary>
    internal sealed class StoryShop
    {
        private readonly Dictionary<int, int> _Paid = new Dictionary<int, int>();

        internal int Stock { get; private set; }

        internal int Cash { get; private set; }

        internal int Price { get; private set; }

        internal StoryShop(int stock, int cash, int price)
        {
            Stock = stock;
            Cash = cash;
            Price = price;
        }

        // False when the event cannot happen: not enough things or money, or a part that is not a whole number.
        internal bool Apply(StoryEvent e)
        {
            switch (e.Kind)
            {
                case StoryEventEnum.Delivery:
                    Stock += e.Count * e.Size;
                    Cash -= e.Count * e.Money;
                    break;
                case StoryEventEnum.Sale:
                    Stock -= e.Count;
                    Cash += e.Count * Price;
                    _Paid[e.Day] = Price;
                    break;
                case StoryEventEnum.Reduced:
                    Stock -= e.Count;
                    Cash += e.Count * (Price - e.Money);
                    break;
                case StoryEventEnum.Part:
                    if (Stock % e.Size != 0) return false;
                    Cash += Stock / e.Size * Price;
                    Stock -= Stock / e.Size;
                    break;
                case StoryEventEnum.Price:
                    Price = e.Money;
                    break;
                case StoryEventEnum.Return:
                    Stock += e.Count;
                    Cash -= e.Count * _Paid[e.Size];
                    break;
                case StoryEventEnum.Broken:
                    Stock -= e.Count;
                    break;
                default:
                    Cash -= e.Money;
                    break;
            }
            return Stock >= 0 && Cash >= 0;
        }
    }
}
