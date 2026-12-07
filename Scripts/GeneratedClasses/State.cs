using System;
using System.Collections.Generic;

namespace MyProject
{
    /// <summary>
    /// 自动生成的数据类，对应 State JSON 配置
    /// 由 JsonToClassGenerator 插件生成
    /// </summary>
    public class State
    {
        /// <summary>原始字段: ID(int)</summary>
        public int ID { get; set; }

        /// <summary>原始字段: name(string)</summary>
        public string Name { get; set; }

        /// <summary>原始字段: positive(int)</summary>
        public int Positive { get; set; }

        /// <summary>原始字段: effect(string)</summary>
        public string Effect { get; set; }

        /// <summary>原始字段: effctType(int)</summary>
        public List<int> EffctType { get; set; }

        /// <summary>原始字段: effctNum(int)</summary>
        public List<int> EffctNum { get; set; }

        /// <summary>原始字段: time(int)</summary>
        public int Time { get; set; }

        /// <summary>原始字段: removeState(int)</summary>
        public List<int> RemoveState { get; set; }
    }
}
