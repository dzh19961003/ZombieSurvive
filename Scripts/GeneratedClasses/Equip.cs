using System;
using System.Collections.Generic;

namespace MyProject
{
    /// <summary>
    /// 自动生成的数据类，对应 Equip JSON 配置
    /// 由 JsonToClassGenerator 插件生成
    /// </summary>
    public class Equip
    {
        /// <summary>原始字段: ID(int)</summary>
        public int ID { get; set; }

        /// <summary>原始字段: name(string)</summary>
        public string Name { get; set; }

        /// <summary>原始字段: type(int)</summary>
        public int Type { get; set; }

        /// <summary>原始字段: damage(double)</summary>
        public double Damage { get; set; }

        /// <summary>原始字段: defence(double)</summary>
        public double Defence { get; set; }

        /// <summary>原始字段: strongAdd(double)</summary>
        public double StrongAdd { get; set; }

        /// <summary>原始字段: speedAdd(double)</summary>
        public double SpeedAdd { get; set; }

        /// <summary>原始字段: brainAdd(double)</summary>
        public double BrainAdd { get; set; }

        /// <summary>原始字段: effectDes(string)</summary>
        public string EffectDes { get; set; }

        /// <summary>原始字段: hasState(int)</summary>
        public int HasState { get; set; }

        /// <summary>原始字段: stateID(int)</summary>
        public int StateID { get; set; }

        /// <summary>原始字段: effectType(int)</summary>
        public int EffectType { get; set; }

        /// <summary>原始字段: effectNum(int)</summary>
        public int EffectNum { get; set; }

        /// <summary>原始字段: battleType(int)</summary>
        public List<int> BattleType { get; set; }

        /// <summary>原始字段: battleNum(int)</summary>
        public List<int> BattleNum { get; set; }
    }
}
