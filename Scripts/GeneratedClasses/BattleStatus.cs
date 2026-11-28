using System;
using System.Collections.Generic;

namespace MyProject
{
    /// <summary>
    /// 自动生成的数据类，对应 BattleStatus JSON 配置
    /// 由 JsonToClassGenerator 插件生成
    /// </summary>
    public class BattleStatus
    {
        /// <summary>原始字段: ID(int)</summary>
        public int ID { get; set; }

        /// <summary>原始字段: description(string)</summary>
        public string Description { get; set; }

        /// <summary>原始字段: des(string)</summary>
        public string Des { get; set; }

        /// <summary>原始字段: maxStacks(int)</summary>
        public int MaxStacks { get; set; }

        /// <summary>原始字段: tickDamagePerStack(int)</summary>
        public int TickDamagePerStack { get; set; }

        /// <summary>原始字段: decayPerTick(int)</summary>
        public int DecayPerTick { get; set; }

        /// <summary>原始字段: damageTakenPctPerStack(int)</summary>
        public int DamageTakenPctPerStack { get; set; }
    }
}
