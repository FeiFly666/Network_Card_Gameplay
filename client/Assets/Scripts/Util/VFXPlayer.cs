using Assets.Scripts.Manager;
using Assets.Scripts.Model;
using Common.Data;
using NetMessage;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UIElements;

namespace Assets.Scripts.Util
{
    public static class VFXPlayer
    {
        //播放属性变化特效
        public static void Play(Vector2 playPosition, EffectType effectType, Transform follow = null, bool isGain = true)
        {
            EffectObject effectPrefab = isGain ? DataManager.Instance.attributeGainVFXs[effectType]
                : DataManager.Instance.attributeLossVFXs[effectType];
            if (effectPrefab == null) { return; }
            EffectObject effect = PoolManager.Instance.GetGameObject<EffectObject>(effectPrefab.gameObject.GetInstanceID());

            if(effect == null) { return; }

            if (follow != null)
            {
                effect.transform.SetParent(follow, false);
                effect.transform.localPosition = playPosition;
            }
            else
            {
                effect.transform.SetParent(BattleEventPlayer.Instance.battleTempRoot, false);
                effect.transform.position = playPosition;
            }

            effect.Play();
        }
        //主要用于攻击技能的特效播放
        public static void Play(Vector2 playPosition, bool needFlip, int id)
        {
            EffectObject effectPrefab = DataManager.Instance.VFXs[id];
            if (effectPrefab == null) { return; }
            EffectObject effect = PoolManager.Instance.GetGameObject<EffectObject>(effectPrefab.gameObject.GetInstanceID());
            if (effect == null) { return; }

            ParticleSystemRenderer ps = effect.GetComponent<ParticleSystemRenderer>();

            effect.transform.SetParent(BattleEventPlayer.Instance.battleTempRoot, false);
            effect.transform.position = playPosition;
            ps.flip = needFlip ? new Vector3(1, ps.flip.y, 0) : new Vector3(0, ps.flip.y, 0);

            effect.Play();
        }
    }
}
