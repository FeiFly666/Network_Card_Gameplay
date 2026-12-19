using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GameServer.Model.Battle
{
    internal class BattleDrawRule
    {
        public enum DrawRoundType
        {
            Initial = 0,
            Attribute = 1,
            Character = 2,
            Random = 3 
        }
        public const int InitialCharacterCount = 2;
        public const int InitialAttributeCount = 2;
        public const int InitialDrawCount = InitialCharacterCount + InitialAttributeCount;

        public const int BaseDrawCount = 3;
        public const int MaxExtraDrawCount = 2;
        public const int MaxDrawCount = BaseDrawCount + MaxExtraDrawCount;

        public const int MaxHandCount = 8;
        public const int RandomCharacterChance = 30;

        //轮次循环
        private static readonly DrawRoundType[] RoundCycle =
        {
            DrawRoundType.Attribute,
            DrawRoundType.Character,
            DrawRoundType.Attribute,
            DrawRoundType.Random
        };

        /// <summary>
        /// 获取当前回合类型
        /// </summary>
        public static DrawRoundType GetDrawRoundType(int round)
        {
            if (round <= 0) throw new ArgumentOutOfRangeException(nameof(round));
            if (round == 1) return DrawRoundType.Initial;

            int index = (round - 2) % RoundCycle.Length;
            return RoundCycle[index];
        }

        public static DrawRoundType GetNextRoundType(int round)
        {;
            return GetDrawRoundType(round + 1);
        }
        public static int GetActualDrawCount(int handCount, int drawCount)
        {
            int remain = MaxHandCount - handCount;
            return Math.Max(0, Math.Min(remain, drawCount));
        }
    }
}
