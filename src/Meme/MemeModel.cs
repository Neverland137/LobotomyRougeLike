using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace NewGameMode
{
    [Serializable]
    public class MemeModel
    {
        public MemeInfo metaInfo;
        public int instanceId;
        public MemeScriptBase script = new MemeScriptBase();
        // Console-granted copies can be barred from the furnace without
        // affecting a normally obtained copy of the same meme definition.
        [System.Runtime.Serialization.OptionalField] public bool furnaceLocked;
        [NonSerialized]
        public GameObject button;
    }
}
