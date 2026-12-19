using System;
using System.Collections;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Assets.Scripts.Util
{
    public class BattleAttackHandler
    {
        public bool Hit {  get; set; }
        public bool Finish {  get; set; }
        public bool Cancelled { get; set;}
        private int hitNum = 0;
        public int playedGroup { get; private set; }

        public void MarkGroupPlayed(int group)
        {
            playedGroup = Math.Max(playedGroup, group);
        }

        public IEnumerator WaitGroupPlayed(int group)
        {
            while (playedGroup < group && !Cancelled && !Finish)
            {
                yield return null;
            }
        }

        public void Refresh()
        {
            Hit = false;
            Finish = false;
            Cancelled = false;
            hitNum = 0;
            playedGroup = 0;
        }

        public void MarkHit()
        {
            hitNum++;
            
        }
        public void MarkFinish()
        {
            Finish = true;
        }
        public IEnumerator WaitHit(int current)
        {
            while (hitNum < current && !Cancelled && !Finish)
            {
                yield return null;
            }

            if (Finish && !Cancelled && hitNum < current)
            {
                UnityEngine.Debug.LogWarning( $"命中次数不足，需要第{current}段，实际命中{hitNum}段");
            }
        }
        public IEnumerator WaitFinish()
        {
            while (!Finish && !Cancelled)
            {
                yield return null;
            }
        }

        public void Close()
        {
            Cancelled = true;
            Finish = true;
        }
    }
}
