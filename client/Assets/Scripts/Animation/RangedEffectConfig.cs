using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace Assets.Scripts.Animation
{
    public enum RangedEffectType
    {
        //即时
        Instant,
        //投射物
        Projectile,
        //连接型
        Beam,
        //区域
        Area
    }
    public enum EffectOrigin
    {
        Self,
        FirePoint,
        AboveTarget,
        Target
    }
    // 群体目标表现方式
    public enum MultiTargetEffectType
    {
        Center,
        EachTarget
    }
    public enum HitMode
    {
        //动画事件
        AnimationEvent,
        //到达目标
        OnArrival,
        //持续时间间隔
        Interval
    }
    public enum BeamDirection
    {
        Horizontal,
        Vertical
    }
    public enum BeamTimingMode
    {
        FixedInterval,
        AnimationDuration 
    }
    [Serializable]
    public class RangedEffectConfig
    {
        [Header("基础配置")]
        public RangedEffectType effectType;
        public EffectOrigin origin;
        public MultiTargetEffectType multiTargetType;
        public HitMode hitMode;

        [Header("特效资源")]
        public GameObject effectPrefab;

        [Header("位置配置")]
        public Vector2 spawnOffset;
        public Vector2 targetOffset = new Vector2(0, 0.5f);
        public float aboveHeight = 10f;

        [Header("投射物配置")]
        [Min(0.01f)]
        public float moveSpeed = 10f;

        public bool needAim = false;
        public bool needScale = false;

        [Min(0f)]
        public float aimDuration = 0.2f;

        [Min(0f)]
        public float scaleDuration = 1.25f;

        public float targetScale = 1.25f;

        [Header("光束配置")]
        public BeamDirection beamDirection;
        public BeamTimingMode beamTimingMode;
        [Min(1f)]
        public float beamLengthPixels = 168f;
        [Min(0f)]
        public float firstHitDelay = 0.1f;
        [Min(0f)]
        public float endDelay = 0.2f;
        public bool followTarget = true;

        [Header("光束命中特效")]
        public GameObject hitEffectPrefab;

        [Min(0.01f)]
        public float hitEffectLifetime = 0.5f;

        [Header("多段配置")]
        [Min(0f)]
        public float launchInterval = 0.2f;

        [Min(0.01f)]
        public float hitInterval = 0.5f;

        [Header("即时特效配置")]
        [Min(0.01f)]
        public float instantLifetime = 1f;
    }
}
