using System;
using System.Collections.Generic;

[Flags]
public enum HeroElement
{
    None      = 0,
    Fire      = 1 << 0, // Hỏa (1)
    Ice       = 1 << 1, // Băng (2)
    Lightning = 1 << 2, // Điện (4)
    Poison    = 1 << 3, // Độc (8)
    Summon    = 1 << 4  // Triệu hồi (16)
}

public interface IHeroElement
{
    HeroElement Elements { get; }
    bool HasElement(HeroElement element);
}

public static class HeroElementExtensions
{
    public static readonly HeroElement[] SingleElements =
    {
        HeroElement.Fire,
        HeroElement.Ice,
        HeroElement.Lightning,
        HeroElement.Poison,
        HeroElement.Summon
    };

    public static bool HasElement(this HeroElement source, HeroElement element)
    {
        if (element == HeroElement.None)
            return source == HeroElement.None;

        return (source & element) == element;
    }

    public static Dictionary<HeroElement, int> CountElements(IEnumerable<IHeroElement> deployedHeroes)
    {
        Dictionary<HeroElement, int> counts = new Dictionary<HeroElement, int>();
        foreach (HeroElement element in SingleElements)
        {
            counts[element] = 0;
        }

        if (deployedHeroes == null)
            return counts;

        foreach (IHeroElement hero in deployedHeroes)
        {
            if (hero == null || hero.Elements == HeroElement.None)
                continue;

            foreach (HeroElement element in SingleElements)
            {
                if ((hero.Elements & element) != 0)
                {
                    counts[element]++;
                }
            }
        }

        return counts;
    }
}
