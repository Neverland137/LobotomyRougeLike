using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace NewGameMode
{
    public class WonderModel
    {
        private static WonderModel _instance;
        public const int MaxBalance = 2000000000;
        public int money;
        int gainLimit = int.MaxValue;

        private WonderModel()
        {
        }
        public static WonderModel instance
        {
            get
            {
                if (WonderModel._instance == null)
                {
                    WonderModel._instance = new WonderModel();
                }
                return WonderModel._instance;
            }
        }

        public void Init(int wonder)
        {
            if (wonder < 0 || wonder > MaxBalance) throw new ArgumentOutOfRangeException("wonder");
            this.money = wonder;
        }

        /*
        public Dictionary<string, object> GetSaveData()
        {
            return new Dictionary<string, object>
        {
            {
                "wonder",
                this.money
            }
        };
        }
        */

        public bool EnoughCheck(int cost)
        {
            return cost >= 0 && money >= 0 && money <= MaxBalance && this.money >= cost;
        }

        public void Add(int added)
        {
            float wonderTimes = 1f;
            foreach (var meme in MemeManager.instance.current_list)
            {
                wonderTimes += meme.script.WonderTimes();
            }
            wonderTimes = MinisterEffects.IncomeMultiplier(wonderTimes, MinisterEffects.Selected("NETZACH"));
            int wonderAdder = 0;
            foreach (var meme in MemeManager.instance.current_list)
            {
                wonderAdder += meme.script.WonderAdder();
            }
            int realAdded = (int)(Math.Round(added * wonderTimes)) + wonderAdder;
            if (realAdded > 0 && MissingMemeRuntime.Has(10050))
                realAdded = (int)Math.Max(0L, Math.Min((long)MaxBalance - this.money, (long)realAdded * 2));
            realAdded = Math.Min(realAdded, gainLimit);
            this.money = (int)Math.Max(0L, Math.Min((long)MaxBalance, (long)this.money + realAdded));

            Harmony_Patch.dayResult[4] += realAdded;
            if (MinisterEffects.Selected("NETZACH")) MinisterEffects.Log("netzach.income", "base="+added+" multiplier="+wonderTimes+" actual="+realAdded);
        }

        public void AddCapped(int added, int maximum)
        {
            if (maximum < 0) throw new ArgumentOutOfRangeException("maximum");
            int previous = gainLimit;
            try { gainLimit = Math.Min(previous, maximum); Add(added); }
            finally { gainLimit = previous; }
        }

        // Exact principal refund: never applies reward multipliers.
        public void RefundExact(int amount)
        {
            if (amount < 0 || money < 0 || (long)money + amount > MaxBalance) throw new ArgumentOutOfRangeException("amount");
            money += amount;
        }

        public bool Pay(int cost)
        {
            if (cost >= 0 && this.money >= cost)
            {
                this.money -= cost;
                return true;
            }
            return false;
        }
    }

    /// <summary>
    /// 更新奇思数量
    /// </summary>
    public class UpdateWonder : MonoBehaviour
    {
        void Update()
        {
            base.gameObject.GetComponent<Text>().text = LocalizeTextDataModel.instance.GetText("Meme_Wonder") + ":" + WonderModel.instance.money;
        }
    }
}
