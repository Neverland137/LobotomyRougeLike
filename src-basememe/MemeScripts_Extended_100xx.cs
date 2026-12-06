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
    public sealed class Meme_10010 : MissingMemeScript
    {
        float timer = 60f;
        public override void OnFixedUpdate()
        {
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = 60f;
            if (EnergyModel.instance.GetEnergy() < 20f) return;
            EnergyModel.instance.SubEnergy(20f);
            foreach (var agent in AgentManager.instance.GetAgentList())
                if (agent != null && !agent.IsDead()) agent.AddUnitBuf(new MemeCourageBuf(agent));
            S1Flow.Trigger("meme.10010", "source=timer energyCost=20 duration=30");
        }
    }

    [Serializable]
    public sealed class Meme_10016 : MissingMemeScript
    {
    }

    [Serializable]
    public sealed class Meme_10029 : MissingMemeScript
    {
    }

    [Serializable]
    public sealed class Meme_10046 : MissingMemeScript
    {
    }

    [Serializable] public sealed class Meme_10044 : MissingMemeScript { }
    [Serializable] public sealed class Meme_10045 : MissingMemeScript { }
}
