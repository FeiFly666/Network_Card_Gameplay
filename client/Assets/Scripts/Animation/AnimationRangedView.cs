using Assets.Scripts.Manager;
using Assets.Scripts.Model;
using Assets.Scripts.Util;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Unity.VisualScripting;
using UnityEngine;
using static UnityEngine.GraphicsBuffer;

namespace Assets.Scripts.Animation
{
    public class AnimationRangedView : AnimationBattleView
    {
        private struct ProjectileInfo
        {
            public Transform transform;
            public Vector3 startPosition;
            public Vector3 targetPosition;
            public Vector3 originalScale;
        }
        private class BeamInfo
        {
            public GameObject instance;
            public SpriteRenderer spriteRenderer;
            public BattleCharacter target;
            public bool isCenter;
            public Vector3 targetPosition;
            public Vector3 hitPosition;

            public Vector3 originalScale;
            public float originalLength;
        }

        [Header("普通攻击表现")]
        [SerializeField] private RangedEffectConfig attackConfig = new RangedEffectConfig();

        [Header("技能表现")]
        [SerializeField] private RangedEffectConfig skillConfig = new RangedEffectConfig();

        [Header("发射位置")]
        [SerializeField] private Transform firePoint;

        [Header("动画等待超时")]
        [SerializeField] private float animationTimeout = 12f;

        private Coroutine currentRoutine;

        private RangedEffectConfig currentConfig;

        private int animationHitCount;
        private int expectedHitCount;

        private bool isPlaying;
        private bool isAiming;

        private bool beamStarted;
        private bool beamEnded;

        private Quaternion originalWeaponRotation;

        private readonly List<GameObject> activeProjectiles = new();
        private readonly List<BeamInfo> activeBeams = new();
        public void AnimBeamStart()
        {
            beamStarted = true;
        }

        public void AnimBeamEnd()
        {
            beamEnded = true;
        }
        public override BattleAttackHandler PlayAttackAnim(BattleCharacter target)
        {
            return PlayRanged(false);
        }
        public override BattleAttackHandler PlaySelectSkillAnim(BattleCharacter target)
        {
            return PlayRanged(true);
        }
        public override BattleAttackHandler PlaySkillAnim()
        {
            return PlayRanged(true);
        }
        public override void AnimMarkHit()
        {
            if (!isPlaying || currentHandler == null || currentHandler.Cancelled)
                return;

            if (currentConfig.effectType != RangedEffectType.Instant)
                return;

            if (currentConfig.hitMode != HitMode.AnimationEvent)
                return;

            if (animationHitCount >= expectedHitCount)
                return;

            animationHitCount++;
        }
        private void LateUpdate()
        {
            if (activeBeams.Count == 0) return;
            if (!isPlaying || currentConfig == null || !IsAlive(owner))
            {
                ClearBeams();
                return;
            }

            RefreshBeams();
        }

        private BattleAttackHandler PlayRanged(bool isSkill)
        {
            BattleTargets targets = owner.currentTargets;

            if (targets == null || !targets.HasTargets)
            {
                Debug.LogWarning($"远程攻击没有有效目标：{owner.name}");
                return null;
            }

            RangedEffectConfig config = isSkill ? skillConfig : attackConfig;

           if(!CheckConfig(config))return null;
            if (isPlaying) CancelCurrentAction();

            int hitCount = isSkill ? owner.skillBattleGroup : owner.attackBattleGroup;

            string trigger = isSkill ? SkillTrigger : AttackTrigger;

            currentConfig = config;

            expectedHitCount = Mathf.Max(1, hitCount);
            animationHitCount = 0;

            beamStarted = false;
            beamEnded = false;

            currentHandler = new BattleAttackHandler();

            isPlaying = true;

            if (isSkill)
                BeginSkill();
            else
                BeginAttack(targets.mainTarget);

            currentRoutine = StartCoroutine(PlayRangedRoutine(config, targets, trigger, hitCount));

            return currentHandler;
        }

        private IEnumerator PlayRangedRoutine(RangedEffectConfig config, BattleTargets targets, string trigger, int hitCount)
        {
            yield return null;
            if (currentHandler.Cancelled)
            {
                FinishCurrentAction();
                yield break;
            }

            //播放角色动画
            anim.SetTrigger(trigger);

            /*//等待角色动画发出完成信号
            while (!animFinished && !currentHandler.Cancelled)
            {
                yield return null;
            }*/


            switch (config.effectType)
            {
                case RangedEffectType.Instant:
                    {
                        yield return PlayInstant(config, targets, hitCount);
                        break;
                    }

                case RangedEffectType.Projectile:
                    {
                        yield return WaitAnimationFinish();

                        if (!currentHandler.Cancelled)
                        {
                            yield return PlayProjectile(config, targets, hitCount);
                        }

                        break;
                    }

                case RangedEffectType.Beam:
                    yield return WaitAnimationFinish();
                    if(!currentHandler.Cancelled)
                    {
                        yield return PlayBeam(config, targets, hitCount);
                    }
                    break;

                default:
                    yield break;
            }
            FinishCurrentAction();
        }

        private IEnumerator PlayInstant(RangedEffectConfig config, BattleTargets targets, int hitCount)
        {
            if (config.hitMode == HitMode.Interval)
            {
                yield return WaitAnimationFinish();

                if (currentHandler.Cancelled)
                    yield break;
            }

            float animationStart = Time.time;
            for (int i = 1; i <= hitCount; i++)
            {
                if (currentHandler.Cancelled)
                    yield break;

                if (config.hitMode == HitMode.AnimationEvent)
                {
                    while (animationHitCount < i && !animFinished && !currentHandler.Cancelled)
                    {
                        if (Time.time - animationStart >= animationTimeout)
                        {
                            Debug.LogError($"{name} 等待命中动画事件超时");

                            currentHandler.Close();

                            yield break;
                        }

                        yield return null;
                    }

                    if (currentHandler.Cancelled)
                        yield break;

                    if (animationHitCount < i)
                    {
                        Debug.LogWarning($"{name} 缺少第{i}段AnimMarkHit事件");

                        yield break;
                    }
                }
                else if (i > 1)
                {
                    yield return WaitInterval(config.hitInterval);

                    if (currentHandler.Cancelled)
                        yield break;
                }

                PlayInstantEffect(config, targets);

                currentHandler.MarkHit();

                if (i < hitCount)
                {
                    yield return currentHandler.WaitGroupPlayed(i);
                }
            }

            if (!currentHandler.Cancelled && !animFinished)
                yield return WaitAnimationFinish();
        }
        private IEnumerator PlayProjectile(RangedEffectConfig config, BattleTargets targets, int hitCount)
        {
            if (config.needAim)
            {
                originalWeaponRotation = weaponMoveRoot.localRotation;

                isAiming = true;

                Vector3 aimPosition =(Vector3)targets.centerPosition + (Vector3)config.targetOffset;

                yield return AimAtTarget(aimPosition, config.aimDuration);
            }

            for (int i = 1; i <= hitCount; i++)
            {
                if (currentHandler.Cancelled)
                    yield break;
                if (i > 1)
                {
                    yield return WaitInterval(config.launchInterval);
                    if (currentHandler.Cancelled)
                        yield break;
                }

                //每段重新确定存活目标位置
                List<Vector3> positions = GetTargetPositions(config, targets);

                if (positions.Count == 0)
                {
                    Debug.LogWarning($"{name} 第{i}段没有有效目标");
                    break;
                }
                // 同一段所有投射物同时发射
                yield return PlayProjectileGroup(config, positions);

                if (currentHandler.Cancelled)
                    yield break;

                //整段只触发一次命中
                currentHandler.MarkHit();
                if (i < hitCount)
                {
                    yield return currentHandler.WaitGroupPlayed(i);
                }

            }
            // 恢复武器旋转
            if (isAiming && !currentHandler.Cancelled)
            {
                yield return RotateWeapon(originalWeaponRotation, config.aimDuration);
                isAiming = false;
            }
        }
        private IEnumerator PlayProjectileGroup(RangedEffectConfig config, List<Vector3> positions)
        {
            List<ProjectileInfo> projectiles = new();

            float maxDistance = 0f;

            // 创建本段全部投射物
            foreach (Vector3 targetPosition in positions)
            {
                Vector3 startPosition = GetSpawnPosition(config, targetPosition);

                GameObject bullet = PoolManager.Instance.GetGameObject(config.effectPrefab.transform).gameObject;

                bullet.transform.SetParent(null, false);
                bullet.transform.SetPositionAndRotation(startPosition, Quaternion.identity);

                activeProjectiles.Add(bullet);

                ProjectileInfo info = new ProjectileInfo
                {
                    transform = bullet.transform,
                    startPosition = startPosition,
                    targetPosition = targetPosition,
                    originalScale = bullet.transform.localScale
                };

                if (config.needScale)
                {
                    bullet.transform.localScale = Vector3.zero;
                }

                float distance = Vector3.Distance(startPosition, targetPosition);

                maxDistance = Mathf.Max(maxDistance, distance);
                projectiles.Add(info);
            }

            if (config.needScale)
            {
                yield return ScaleProjectiles(projectiles, config);
            }

            if (currentHandler.Cancelled)
                yield break;

            //同段投射物使用相同的飞行时间
            float duration = maxDistance / config.moveSpeed;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                if (currentHandler.Cancelled)
                    yield break;

                elapsed += Time.deltaTime;

                float progress = Mathf.Clamp01(elapsed / duration);
                foreach (var projectile in projectiles)
                {
                    if (projectile.transform == null)
                        continue;

                    projectile.transform.position = Vector3.Lerp(projectile.startPosition, projectile.targetPosition, progress);
                }

                yield return null;
            }

            foreach (var projectile in projectiles)
            {
                if (projectile.transform == null)
                    continue;

                projectile.transform.position = projectile.targetPosition;
            }

            ClearProjectiles();
        }
        private IEnumerator PlayBeam(RangedEffectConfig config, BattleTargets targets, int hitCount)
        {
            var clips = anim.GetCurrentAnimatorClipInfo(0);
            if (clips.Length == 0)
                yield break;

            AnimationClip clip = clips[0].clip;

            float startTime = -1f;
            float endTime = -1f;

            foreach (var evt in clip.events)
            {
                if (config.beamTimingMode == BeamTimingMode.FixedInterval)
                {
                    if (evt.functionName == nameof(AnimationFinish))
                    {
                        startTime = evt.time;
                        endTime = clip.length;
                        break;
                    }
                }
                else
                {
                    if (evt.functionName == nameof(AnimBeamStart))startTime = evt.time;
                    if (evt.functionName == nameof(AnimBeamEnd))endTime = evt.time;
                }
            }

            if (startTime < 0f || endTime <= startTime)
            {
                Debug.LogError($"{name} 射线持续时间配置错误");
                yield break;
            }

            float duration = endTime - startTime;
            float hitDuration = Mathf.Max(0f, duration - config.firstHitDelay - config.endDelay);
            float interval = hitCount > 1 ? hitDuration / (hitCount - 1) : 0f;

            if (config.needAim)
            {
                originalWeaponRotation = weaponMoveRoot.transform.localRotation;
                isAiming = true;

                Vector3 aimPosition = (Vector3)targets.centerPosition + (Vector3)config.targetOffset;
                yield return AimAtTarget(aimPosition, config.aimDuration);
            }

            if (currentHandler.Cancelled) yield break;

            if (config.beamTimingMode == BeamTimingMode.AnimationDuration)
            {
                while (!beamStarted && !currentHandler.Cancelled)
                {
                    yield return null;
                }
            }

            if (currentHandler.Cancelled)
                yield break;

            CreateBeams(config, targets);

            if (activeBeams.Count == 0)
            {
                Debug.LogWarning($"{name} 没有有效的Beam目标");
                yield break;
            }
            yield return WaitInterval(config.firstHitDelay);

            for (int i = 1; i <= hitCount; i++) 
            {
                if(currentHandler.Cancelled) yield break;
                RefreshBeams();

                if (activeBeams.Count <= 0) break;

                PlayBeamHitEffect(config);
                currentHandler.MarkHit();
                float hitTime = Time.time;

                if(i < hitCount)
                {
                    yield return currentHandler.WaitGroupPlayed(i);
                    if (currentHandler.Cancelled)yield break;

                    float remaining = interval - (Time.time - hitTime);
                    if (remaining > 0f)
                    {
                        yield return WaitInterval(remaining);
                    }
                }
            }
            if (currentHandler.Cancelled) yield break;
            yield return WaitInterval(config.endDelay);

            ClearBeams();
            if (isAiming && !currentHandler.Cancelled)
            {
                yield return RotateWeapon(originalWeaponRotation, config.aimDuration);
                if (!currentHandler.Cancelled) isAiming = false;
            }
        }

        private void CreateBeams(RangedEffectConfig config, BattleTargets targets)
        {
            if(targets.isMultiTarget && config.multiTargetType == MultiTargetEffectType.Center)
            {
                if (!targets.targets.Exists(IsAlive)) return;
                CreateBeam(config, null, targets.centerPosition, true);
                return;

            }
            foreach(var target in targets.targets)
            {
                if(!IsAlive(target)) continue;

                CreateBeam(config, target, targets.centerPosition, false);
            }
        }
        private void CreateBeam(RangedEffectConfig config, BattleCharacter target, Vector3 targetPosition, bool isCenter)
        {
            Vector3 endPosition = targetPosition + (Vector3)config.targetOffset;
            Vector3 startPosition = GetSpawnPosition(config, endPosition);

            GameObject instance = PoolManager.Instance.GetGameObject(config.effectPrefab.transform).gameObject;
            instance.transform.SetParent(null, false);
            instance.transform.SetPositionAndRotation(startPosition, Quaternion.identity);

            SpriteRenderer spriteRenderer = instance.GetComponent<SpriteRenderer>();
            BeamInfo beam = new BeamInfo
            {
                instance = instance,
                spriteRenderer = spriteRenderer,
                target = target,
                targetPosition = targetPosition,
                isCenter = isCenter,
                hitPosition = endPosition,
                originalScale = instance.transform.localScale,
                originalLength = config.beamLengthPixels / spriteRenderer.sprite.pixelsPerUnit
            };
            activeBeams.Add(beam);
            UpdateBeamPosition(beam);
        }
        private void RefreshBeams()
        {
            for (int i = activeBeams.Count - 1; i >= 0; i--)
            {
                BeamInfo beam = activeBeams[i];
                if(beam == null || beam.instance == null)
                {
                    activeBeams.RemoveAt(i);
                    continue;
                }

                bool isVaild;
                if(beam.isCenter)
                {
                    isVaild = owner.currentTargets != null && owner.currentTargets.targets.Exists(IsAlive);
                }
                else
                {
                    isVaild = IsAlive(beam.target);
                }
                if(!isVaild)
                {
                    PoolManager.Instance.ReleaseGameObject(beam.instance.transform);
                    activeBeams.RemoveAt(i);
                    continue;
                }
                UpdateBeamPosition(beam);
            }
        }
        private void ClearBeams()
        {
            foreach(var beam in activeBeams)
            {
                if (beam.instance != null) PoolManager.Instance.ReleaseGameObject(beam.instance.transform);
            }
            activeBeams.Clear();
        }
        private void UpdateBeamPosition(BeamInfo beam)
        {
            Vector3 targetPosition = beam.targetPosition;
            if(currentConfig.followTarget && !beam.isCenter && beam.target != null)
            {
                targetPosition = beam.target.transform.position;
            }
            Vector3 endPosition = targetPosition + (Vector3)currentConfig.targetOffset;
            Vector3 startPosition = GetSpawnPosition(currentConfig, targetPosition);
            beam.hitPosition = endPosition;

            UpdateBeamTransform(beam, startPosition, endPosition);
;       }
        private void UpdateBeamTransform(BeamInfo beam, Vector3 startPosition, Vector3 endPosition)
        {
            Transform beamTransform = beam.instance.transform;
            Vector2 direction = endPosition - startPosition;

            float distance = direction.magnitude;

            if (distance <= 0.0001f)
            {
                beam.spriteRenderer.enabled = false;
                return;
            }

            beam.spriteRenderer.enabled = true;

            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            float lengthScale = distance / beam.originalLength;
            Vector3 scale = beam.originalScale;

            switch (currentConfig.beamDirection)
            {
                case BeamDirection.Horizontal:
                    {
                        beamTransform.position = startPosition;
                        beamTransform.rotation = Quaternion.Euler(0f, 0f, angle);
                        scale.x = lengthScale;
                        break;
                    }

                case BeamDirection.Vertical:
                    {
                        beamTransform.position = endPosition;
                        beamTransform.rotation = Quaternion.Euler(0f, 0f, angle + 90f);
                        scale.y = lengthScale;
                        break;
                    }
            }
            beamTransform.localScale = scale;
        }
        private void PlayBeamHitEffect(RangedEffectConfig config)
        {
            if (config.hitEffectPrefab == null)
                return;

            foreach (var beam in activeBeams)
            {
                if (beam.instance == null)
                    continue;
                Transform effect = PoolManager.Instance.GetGameObject(config.hitEffectPrefab.transform);

                effect.SetParent(BattleEventPlayer.Instance.battleTempRoot, false);
                effect.SetPositionAndRotation(beam.hitPosition, Quaternion.identity);

                PoolManager.Instance.ReleaseGameObject(effect, Mathf.Max(0.01f, config.hitEffectLifetime));
            }
        }
        private IEnumerator AimAtTarget(Vector3 targetPosition, float duration)
        {
            Transform space = weaponMoveRoot.parent;

            Vector3 localHitPos = space.InverseTransformPoint(targetPosition);

            Vector3 localWeaponPos = space.InverseTransformPoint(weaponMoveRoot.position);

            Vector3 direction = localHitPos - localWeaponPos;

            if (direction.sqrMagnitude <= 0.0001f)
                yield break;

            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

            Quaternion targetRotation = Quaternion.Euler(0, 0, angle);

            yield return RotateWeapon(targetRotation, duration);
        }
        private IEnumerator RotateWeapon(Quaternion targetRotation, float duration)
        {
            Quaternion startRotation = weaponMoveRoot.localRotation;

            float elapsed = 0f;

            while (elapsed < duration)
            {
                if (currentHandler.Cancelled)
                    yield break;

                elapsed += Time.deltaTime;

                weaponMoveRoot.localRotation = Quaternion.Slerp(startRotation, targetRotation, Mathf.Clamp01(elapsed / duration));

                yield return null;
            }

            weaponMoveRoot.localRotation = targetRotation;
        }
        private IEnumerator ScaleProjectiles(List<ProjectileInfo> projectiles, RangedEffectConfig config)
        {
            float duration = config.scaleDuration;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                if (currentHandler.Cancelled)
                    yield break;

                elapsed += Time.deltaTime;

                float progress = Mathf.Clamp01(elapsed / duration);

                foreach (var projectile in projectiles)
                {
                    if (projectile.transform == null)
                        continue;
                    projectile.transform.localScale =projectile.originalScale * config.targetScale *progress;
                }
                yield return null;
            }

            foreach (var projectile in projectiles)
            {
                if (projectile.transform == null)
                    continue;

                projectile.transform.localScale = projectile.originalScale * config.targetScale;
            }
        }
        private void PlayInstantEffect(RangedEffectConfig config, BattleTargets targets)
        {
            //完全通过动画事件播放特效
            if (config.effectPrefab == null)
                return;

            List<Vector3> points = GetTargetPositions(config, targets);

            foreach (Vector3 point in points)
            {
                Vector3 position = GetSpawnPosition(config, point);

                Transform effect = PoolManager.Instance.GetGameObject<Transform>(config.effectPrefab.transform);
                effect.SetParent(BattleEventPlayer.Instance.battleTempRoot, false);;
                effect.SetPositionAndRotation(position, Quaternion.identity);

                PoolManager.Instance.ReleaseGameObject(effect, Mathf.Max(0.01f, config.instantLifetime));

                if (config.origin == EffectOrigin.Self || config.origin == EffectOrigin.FirePoint)
                    break;
            }
        }
        private List<Vector3> GetTargetPositions(RangedEffectConfig config, BattleTargets targets)
        {
            List<Vector3> positions = new();

            Vector3 offset = config.targetOffset;

            if (targets.isMultiTarget && config.multiTargetType == MultiTargetEffectType.Center)
            {
                foreach (var target in targets.targets)
                {
                    if (!IsAlive(target))
                        continue;

                    positions.Add((Vector3)targets.centerPosition + offset);
                    break;
                }
                return positions;
            }
            foreach (var target in targets.targets)
            {
                if (!IsAlive(target))
                    continue;

                positions.Add(target.transform.position + offset);
            }
            return positions;
        }
        private Vector3 GetSpawnPosition(RangedEffectConfig config, Vector3 targetPosition)
        {
            Vector3 position;

            switch (config.origin)
            {
                case EffectOrigin.Self:
                    position = owner.transform.position;
                    break;

                case EffectOrigin.FirePoint:
                    position = firePoint.position;
                    break;

                case EffectOrigin.AboveTarget:
                    position = targetPosition + Vector3.up * config.aboveHeight;
                    break;

                case EffectOrigin.Target:
                    position = targetPosition;
                    break;

                default:
                    position = owner.transform.position;
                    break;
            }

            return position + (Vector3)config.spawnOffset;
        }
        private bool IsAlive(BattleCharacter target)
        {
            return target != null
                && target.character != null
                && !target.isDead
                && target.character.CurHP > 0;
        }
        private IEnumerator WaitAnimationFinish()
        {
            float elapsed = 0f;

            while (!animFinished && !currentHandler.Cancelled)
            {
                elapsed += Time.deltaTime;

                if (elapsed >= animationTimeout)
                {
                    Debug.LogError($"{name} 动画等待超时，请检查AnimationFinish事件");

                    currentHandler.Close();

                    yield break;
                }

                yield return null;
            }
        }

        private bool CheckConfig(RangedEffectConfig config)
        {
            if (config == null)
            {
                Debug.LogError($"{name} 远程表现配置为空");
                return false;
            }

            switch (config.effectType)
            {
                case RangedEffectType.Instant:
                    {
                        if (config.hitMode != HitMode.AnimationEvent && config.hitMode != HitMode.Interval)
                        {
                            Debug.LogError($"{name} Instant命中模式错误");
                            return false;
                        }

                        break;
                    }

                case RangedEffectType.Projectile:
                    {
                        if (config.effectPrefab == null)
                        {
                            Debug.LogError($"{name} 缺少投射物预制体");
                            return false;
                        }

                        if (config.moveSpeed <= 0f)
                        {
                            Debug.LogError($"{name} 投射物速度必须大于0");
                            return false;
                        }

                        if (config.hitMode != HitMode.OnArrival)
                        {
                            Debug.LogError($"{name} Projectile需要使用OnArrival");
                            return false;
                        }

                        if (config.needAim && (weaponMoveRoot == null || weaponMoveRoot.parent == null))
                        {
                            Debug.LogError($"{name} 缺少瞄准节点");
                            return false;
                        }

                        break;
                    }
                case RangedEffectType.Beam:
                    {
                        if (config.effectPrefab == null)
                        {
                            Debug.LogError($"{name} 缺少Beam预制体");
                            return false;
                        }

                        if (config.hitMode != HitMode.Interval)
                        {
                            Debug.LogError($"{name} Beam需要使用Interval");
                            return false;
                        }

                        if (config.hitInterval <= 0f)
                        {
                            Debug.LogError($"{name} Beam命中间隔必须大于0");
                            return false;
                        }

                        if (config.needAim && (weaponMoveRoot == null || weaponMoveRoot.parent == null))
                        {
                            Debug.LogError($"{name} 缺少瞄准节点");
                            return false;
                        }

                        if (config.origin == EffectOrigin.Target && config.spawnOffset.sqrMagnitude <= 0.0001f)
                        {
                            Debug.LogError($"{name} Beam起点与终点重合");
                            return false;
                        }
                    }
                    break;
                default:
                    Debug.LogWarning($"{name} 尚未支持表现类型 {config.effectType}");
                    return false;
            }

            if (config.effectPrefab != null && config.origin == EffectOrigin.FirePoint && firePoint == null)
            {
                Debug.LogError($"{name} 缺少FirePoint");
                return false;
            }

            return true;
        }
        private IEnumerator WaitInterval(float duration)
        {
            float elapsed = 0f;

            while (elapsed < duration)
            {
                if (currentHandler.Cancelled)yield break;

                elapsed += Time.deltaTime;

                yield return null;
            }
        }
        private void CleanupAction()
        {
            ClearProjectiles();
            ClearBeams();

            if (isAiming && weaponMoveRoot != null)
            {
                weaponMoveRoot.localRotation = originalWeaponRotation;
            }

            isAiming = false;
            isPlaying = false;

            currentConfig = null;
            currentRoutine = null;

            animationHitCount = 0;
            expectedHitCount = 0;

            ClearAttack();
        }
        private void FinishCurrentAction()
        {
            bool autoBackToIdle =currentConfig.effectType != RangedEffectType.Beam || currentConfig.beamTimingMode == BeamTimingMode.FixedInterval;
            CleanupAction();

            if (autoBackToIdle && anim != null && anim.isActiveAndEnabled && owner != null && !owner.isDead)
            {
                AnimationBackToIdle();
            }

            if (Skill != null)
                Skill.SetActive(false);

            if (currentHandler != null && !currentHandler.Cancelled)
            {
                currentHandler.MarkFinish();
            }
        }
        private void CancelCurrentAction()
        {
            currentHandler?.Close();

            if (currentRoutine != null)
            {
                StopCoroutine(currentRoutine);
            }

            CleanupAction();

            if (Skill != null)
                Skill.SetActive(false);
        }

        private void ClearProjectiles()
        {
            foreach (var projectile in activeProjectiles)
            {
                if (projectile != null) PoolManager.Instance.ReleaseGameObject(projectile.transform);
            }

            activeProjectiles.Clear();
        }

        private void OnDisable()
        {
            if (isPlaying)
            {
                CancelCurrentAction();
            }
        }
    }
}
