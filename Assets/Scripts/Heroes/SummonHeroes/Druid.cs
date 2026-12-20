using UnityEngine;

public class Druid : SummonHeroes
{
    private EntAI ent;

    protected override bool MaintainPermanentSummonCount => true;

    protected override void Start()
    {
        base.Start();

        if (summonedUnit != null)
        {
            ent = summonedUnit.GetComponent<EntAI>();
        }
    }

    protected override void Summon()
    {
        base.Summon();

        if (summonedUnit != null)
        {
            ent = summonedUnit.GetComponent<EntAI>();
        }

    }

    public override bool HasActiveSkill => false;

    protected override bool CanUseSkill()
    {
        return false;
    }

    public override void UseSkill()
    {
        
    }
}
