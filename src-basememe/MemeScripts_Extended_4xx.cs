using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using HPHelper;

namespace NewGameMode
{
    // Provisional scripts for designs not yet present in BaseMeme.txt.
    // XML can reference Meme_<id> after the ID is confirmed.


    [Serializable]
    public sealed class Meme_401 : MissingMemeScript
    {
        public override void OnGet()
        {
            base.OnGet();
            Harmony_Patch.logger.Info("Meme78 next-creature=100001 confession-probability=boosted");
        }
    }

    [Serializable]
    public sealed class Meme_402 : MissingMemeScript
    {
    }

    [Serializable]
    public sealed class Meme_403 : MissingMemeScript
    {
        public override void OnGiveDamage(UnitModel actor, UnitModel target, ref DamageInfo dmg)
        {
            int stacks = MissingMemeRuntime.ReadInt(this) / 1000;
            if (stacks > 0)
            {
                float multiplier = 1f + stacks * .10f;
                dmg.min *= multiplier;
                dmg.max *= multiplier;
            }
        }
    }
}
