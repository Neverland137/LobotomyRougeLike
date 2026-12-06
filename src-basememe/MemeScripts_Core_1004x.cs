using Harmony;
using HPHelper;
using NewGameMode;

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;

using UnityEngine;

using static BaseMeme.Meme_10007;
using static NewGameMode.EnergyAndOverload_Patch;

namespace BaseMeme
{




    // S1-R04: derive these rules from the current ordered list when generating a shelf.
    // No cumulative static OnGet/OnInit/OnRelease effects; restoring a run does not replay them.
    [Serializable] public class Meme_10040 : MemeScriptBase { }
    [Serializable] public class Meme_10041 : MemeScriptBase { }
    [Serializable] public class Meme_10042 : MemeScriptBase { }
    [Serializable] public class Meme_10043 : MemeScriptBase { }
}
