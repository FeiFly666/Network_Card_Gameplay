using Assets.Scripts.Manager;
using Common;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.RedDot
{
    public class RedDotBinding
    {
        public Image RedDotImage { get; set; }
        public Dictionary<(string chainKey, int level), RedDotNode> Registration { get; set; } = new Dictionary<(string chainKey, int level), RedDotNode>();
    }

    public class RedDotSystem : Singleton<RedDotSystem>
    {
        //所有节点
        private readonly Dictionary<string, RedDotNode> m_nodes = new Dictionary<string, RedDotNode>();
        //所有链路
        private readonly Dictionary<string, RedDotNode[]> m_chains = new Dictionary<string, RedDotNode[]>();
        //所有UI注册信息
        private readonly Dictionary<RectTransform, RedDotBinding> m_bindings = new Dictionary<RectTransform, RedDotBinding>();
        //动态建立的父子关系
        private readonly HashSet<(RedDotNode parent, RedDotNode child)> m_dynamicEdges = new HashSet<(RedDotNode parent, RedDotNode child)>();
        //等待刷新红点的UI
        private readonly HashSet<RectTransform> m_dirtyTargets = new HashSet<RectTransform>();
        //当前正在处理的UI
        private readonly List<RectTransform> m_refreshBuffer = new List<RectTransform>();
        //用于获取父节点时的临时存储
        private HashSet<RedDotNode> m_ancestorBuffer = new HashSet<RedDotNode>();
        //红点预制体
        private Image m_redDotPrefab;

        private const int DirectNodeLevel = 0;

        private bool m_isLoading;

        public void Init()
        {
            if (m_isLoading) return;
            if (m_redDotPrefab != null)
            {
                PreparePool();
                return;
            }
            m_isLoading = true;
            UIManager.Instance.GetUIPrefab<Image>("Share/UIRedDot", prefab =>
            {
                m_isLoading = false;
                if(prefab == null)
                {
                    Debug.LogError("红点预制体加载失败");
                    return;
                }

                m_redDotPrefab = prefab;
                PreparePool();
            });

        }

        private void PreparePool()
        {
            PoolManager.Instance.CreateGameObjectPool<Image>(m_redDotPrefab, maxNum: 64, preWarmNum: 0);

            //防止创建前已有注册UI
            foreach (var target in m_bindings.Keys)
            {
                m_dirtyTargets.Add(target);
            }
        }

        /// <summary>
        /// 创建红点链路
        /// </summary>
        /// <param name="chainKey">链路名称</param>
        /// <param name="nodeKeys">具体节点名称</param>
        /// <returns>是否成功</returns>
        public bool CreateChain(string chainKey, params string[] nodeKeys)
        {
            if(string.IsNullOrWhiteSpace(chainKey))
            {
                Debug.LogError("红点链路Key不能为空");
                return false;
            }

            if(nodeKeys == null || nodeKeys.Length == 0)
            {
                Debug.LogError("链路节点不能为空");
                return false;
            }

            if (m_chains.ContainsKey(chainKey))
            {
                Debug.LogError($"红点链路 {chainKey} 已存在");
                return false;
            }
            RedDotNode[] chain = new RedDotNode[nodeKeys.Length];
            HashSet<string> uniqueKeys = new HashSet<string>();
            m_ancestorBuffer.Clear();

            //先建图后增加引用关系，防止建图失败提前建立关系
            for(int i = 0; i < nodeKeys.Length; i++)
            {
                string nodeKey = nodeKeys[i];
                if(string.IsNullOrWhiteSpace(nodeKey))
                {
                    Debug.LogError($"链路 {chainKey} 第 {i+1} 节点Key为空");
                    return false;
                }

                if(!uniqueKeys.Add(nodeKey))
                {
                    Debug.LogError($"链路 {chainKey} 节点 {nodeKey} 重复");
                    return false;
                }

                if(!m_nodes.TryGetValue(nodeKey,out var node))
                {
                    node = new RedDotNode(nodeKey);
                }

                if(m_ancestorBuffer.Contains(node))
                {
                    Debug.LogError($"红点链路 {chainKey} 在节点 {nodeKey} 产生循环引用");
                    return false;
                }

                node.CollectAncestors(m_ancestorBuffer);
                chain[i] = node;
            }

            foreach(var node in chain)
            {
                if(!m_nodes.ContainsKey(node.Key))
                {
                    m_nodes.Add(node.Key, node);
                }
            }

            for (int i = 0; i < chain.Length - 1; i++)
            {
                chain[i].AddChild(chain[i + 1]);
            }

            m_chains.Add(chainKey, chain);

            for(int i = chain.Length - 1 - 1; i >=0; i--)
            {
                RefreshNodeState(chain[i]);
            }

            return true;
        }

        /// <summary>
        /// 删除链路
        /// </summary>
        /// <param name="chainKey">链路名称</param>
        /// <returns></returns>
        public bool RemoveChain(string chainKey)
        {
            if (string.IsNullOrWhiteSpace(chainKey)) return false;
            if (!m_chains.TryGetValue(chainKey, out var chain)) return false;
            
            m_chains.Remove(chainKey);
            m_ancestorBuffer.Clear();

            //解除属于当前链路的UI注册关系
            for (int i = 0; i < chain.Length; i++)
            {
                foreach(var target in chain[i].Targets.ToArray())
                {
                    UnregisterTarget((chainKey, i + 1), target);
                }
            }
            //收集其他链路仍在使用的节点及父子关系
            var usedNodes = new HashSet<RedDotNode>();
            var usedEdges = new HashSet<(RedDotNode parent, RedDotNode child)>();

            foreach(var remainingChain in m_chains.Values)
            {
                usedNodes.UnionWith(remainingChain);
                for (int i = 1; i < remainingChain.Length; i++)
                {
                    usedEdges.Add((remainingChain[i - 1], remainingChain[i]));
                }
            }
            for (int i = chain.Length - 1 - 1; i >= 0; i--)
            {
                var parent = chain[i];
                var child = chain[i + 1];
                //其他固定链路有使用 或者 是动态建立的连接
                if (usedEdges.Contains((parent, child))) continue;
                if (m_dynamicEdges.Contains((parent, child))) continue;

                parent.Children.Remove(child);
                child.Parents.Remove(parent);
                if(child.IsActive)
                {
                    RefreshNodeState(parent);
                }
            }
            //清理已经没有任何引用关系的节点
            foreach (var node in chain)
            {
                if (usedNodes.Contains(node)) continue;
                if (node.Targets.Count > 0) continue;
                if (node.Parents.Count > 0) continue;
                if (node.Children.Count > 0) continue;

                m_nodes.Remove(node.Key);
            }
            return true;
        }

        /// <summary>
        /// 注册UI到指定链路（链路和层级）
        /// </summary>
        /// <param name="chainKey">链路名称</param>
        /// <param name="level">节点下标</param>
        /// <param name="target">目标UI</param>
        public bool Register(string chainKey, int level, RectTransform target)
        {
            if (target == null) return false;

            if (!m_chains.ContainsKey(chainKey))
            {
                Debug.LogError($"红点链路 {chainKey} 不存在");
                return false;
            }

            if(!TryGetNode(chainKey, level, out var node))
            {
                return false;
            }

            return RegisterTarget((chainKey, level), node, target);
        }

        /// <summary>
        /// 注册UI到指定链路（节点Key）
        /// </summary>
        /// <param name="nodeKey">节点名称</param>
        /// <param name="target">目标UI</param>
        public bool Register(string nodeKey, RectTransform target)
        {
            if (string.IsNullOrWhiteSpace(nodeKey)) return false;
            if (!m_nodes.TryGetValue(nodeKey, out var node)) return false;

            return RegisterTarget((nodeKey, DirectNodeLevel), node, target);
        }
        private bool RegisterTarget((string chainKey, int level) key, RedDotNode node, RectTransform target)
        {
            if (target == null) return false;
            if (!m_bindings.TryGetValue(target, out var binding))
            {
                binding = new RedDotBinding();
                m_bindings.Add(target, binding);
            }

            // 防止重复注册
            if (binding.Registration.ContainsKey(key))
            {
                return true;
            }

            binding.Registration.Add(key, node);
            node.Targets.Add(target);
            m_dirtyTargets.Add(target);

            return true;
        }

        /// <summary>
        /// 注销UI与指定链路节点的注册关系
        /// </summary>
        /// <param name="chainKey"></param>
        /// <param name="level"></param>
        /// <param name="target"></param>
        /// <returns></returns>
        public bool UnRegister(string chainKey, int level, RectTransform target)
        {
            if (level < 1) return false;
            return UnregisterTarget((chainKey, level), target);
        }

        /// <summary>
        /// 注销UI与指定链路节点的注册关系(节点Key)
        /// </summary>
        /// <param name="nodeKey"></param>
        /// <param name="target"></param>
        public bool UnRegister(string nodeKey, RectTransform target)
        {
            return UnregisterTarget((nodeKey, DirectNodeLevel),target);
        }

        private bool UnregisterTarget((string chainKey, int level) key, RectTransform target)
        {
            if (ReferenceEquals(target, null)) return false;

            if (!m_bindings.TryGetValue(target, out var binding)) return false;
            if (!binding.Registration.TryGetValue(key, out var node)) return false;
            binding.Registration.Remove(key);

            //判断是否还有其他链路注册到同一个节点
            if (!binding.Registration.ContainsValue(node))
            {
                node.Targets.Remove(target);
            }

            //已经没有注册关系，也没有红点实例
            if (binding.Registration.Count == 0 && binding.RedDotImage == null)
            {
                m_dirtyTargets.Remove(target);
                m_bindings.Remove(target);
            }
            else
            {
                m_dirtyTargets.Add(target);
            }

            return true;
        }

        /// <summary>
        /// (用于动态节点)增加子节点
        /// </summary>
        /// <param name="parentKey">父节点名称</param>
        /// <param name="nodeKey">子节点名称</param>
        public bool AddChildNode(string parentKey, string nodeKey)
        {
            if ((string.IsNullOrWhiteSpace(parentKey) || string.IsNullOrWhiteSpace(nodeKey) || parentKey == nodeKey))
            {
                return false;
            }

            if (!m_nodes.TryGetValue(parentKey, out var parent)) return false; 
            if(!m_nodes.TryGetValue(nodeKey, out var child))
            {
                child = new RedDotNode(nodeKey);
                m_nodes.Add(nodeKey, child);
            }
            else
            {
                if (parent.Children.Contains(child))
                {
                    m_dynamicEdges.Add((parent, child));
                    return true;
                }
                m_ancestorBuffer.Clear();

                parent.CollectAncestors(m_ancestorBuffer);

                if(m_ancestorBuffer.Contains(child)) return false;
            }
            parent.AddChild(child);
            m_dynamicEdges.Add((parent, child));

            if (child.IsActive)
            {
                RefreshNodeState(parent);
            }

            return true;
        }

        /// <summary>
        /// (用于动态节点)删除子节点
        /// </summary>
        /// <param name="nodeKey">子节点名称</param>
        public bool RemoveActiveNode(string nodeKey)
        {
            if (string.IsNullOrWhiteSpace(nodeKey)) return false;
            if (!m_nodes.TryGetValue(nodeKey, out var node)) return false;

            //禁止直接删除固定链路中的节点
            foreach (var chain in m_chains.Values)
            {
                if (Array.IndexOf(chain, node) >= 0)
                {
                    Debug.LogWarning( $"节点 {nodeKey} 仍属于固定链路，不能单独删除");
                    return false;
                }
            }

            foreach(var target in node.Targets.ToArray())
            {
                if (!m_bindings.TryGetValue(target, out var binding)) continue;
                foreach(var register in binding.Registration.ToArray())
                {
                    if (register.Value != node) continue;
                    //UnRegister(register.Key.chainKey, register.Key.level, target);
                    UnregisterTarget(register.Key, target);
                }
            }

            foreach(var child in node.Children)
            {
                child.Parents.Remove(node);
                m_dynamicEdges.Remove((node, child));
            }
            foreach(var parent in node.Parents)
            {
                parent.Children.Remove(node);
                m_dynamicEdges.Remove((parent, node));
            }

            m_nodes.Remove(nodeKey);
            if(node.IsActive)
            {
                foreach(var parent in node.Parents)
                    RefreshNodeState(parent);
            }
            node.Parents.Clear();
            node.Children.Clear();
            node.Targets.Clear();

            return true;
        }

        /// <summary>
        /// 设置链路节点状态（链路+层级）
        /// </summary>
        /// <param name="chainKey">链路名称</param>
        /// <param name="level">节点位置</param>
        /// <param name="active">状态</param>
        public bool SetState(string chainKey, int level, bool active)
        {
            if(!TryGetNode(chainKey, level, out var node)) { return false;}

            return SetNodeState(node, active);
        }

        /// <summary>
        /// 设置链路节点状态（节点Key）
        /// </summary>
        /// <param name="nodeKey">节点Key</param>
        /// <param name="active">状态</param>
        /// <returns></returns>
        public bool SetState(string nodeKey, bool active)
        {
            if (string.IsNullOrWhiteSpace(nodeKey)) return false;
            if (!m_nodes.TryGetValue(nodeKey, out var node)) return false;

            return SetNodeState(node, active);
        }

        private bool SetNodeState(RedDotNode node, bool active)
        {
            if (node.SelfActive == active) return true;

            node.SelfActive = active;
            RefreshNodeState(node);

            return true;
        }
        /// <summary>
        /// 刷新节点状态
        /// </summary>
        private void RefreshNodeState(RedDotNode node)
        {
            bool active = node.SelfActive;

            // 自身红点解出时，判断子节点
            if(!active)
            {
                foreach(var child in node.Children)
                {
                    if(child.IsActive)
                    {
                        active = true;
                        break;
                    }
                }
            }
            // 状态未发生改变
            if (node.IsActive == active) return;
            node.IsActive = active;

            //TODO:红点刷新逻辑
            foreach (var target in node.Targets)
            {
                m_dirtyTargets.Add(target);
            }

            foreach (var parent in node.Parents)
            {
                RefreshNodeState(parent);
            }
        }

        /// <summary>
        /// 处理UI
        /// </summary>
        public void FlushPending()
        {
            if (m_redDotPrefab == null) return;
            if (m_dirtyTargets.Count == 0) return;

            m_refreshBuffer.Clear();
            m_refreshBuffer.AddRange(m_dirtyTargets);

            m_dirtyTargets.Clear();

            foreach(var target in m_refreshBuffer)
            {
                if (!m_bindings.TryGetValue(target, out var binding)) continue;

                //已经被销毁的UI
                if (target == null)
                {
                    foreach (var node in binding.Registration.Values)
                    {
                        node.Targets.Remove(target);
                    }
                    m_bindings.Remove(target);

                    continue;
                }

                RefreshBinding(target, binding);

                //已经没有注册关系，清理绑定信息
                if (binding.Registration.Count == 0)
                {
                    m_bindings.Remove(target);
                }
            }
            m_refreshBuffer.Clear();
        }

        /// <summary>
        /// 重新绑定UI对应的红点节点
        /// </summary>
        /// <param name="oldNodeKey">旧节点Key</param>
        /// <param name="newNodeKey">新节点Key</param>
        /// <param name="target">目标UI</param>
        public bool Rebind(string oldNodeKey, string newNodeKey, RectTransform target)
        {
            if (target == null) return false;
            // 注册新节点
            bool registered = Register(newNodeKey, target);
            // 解除旧节点的注册关系
            if (!string.IsNullOrWhiteSpace(oldNodeKey) && (oldNodeKey != newNodeKey || !registered))
            {
                UnRegister(oldNodeKey, target);
            }

            // 立即同步已有红点实例的显示状态
            if (m_bindings.TryGetValue(target, out var binding) &&binding.RedDotImage != null)
            {
                binding.RedDotImage.enabled = HasActiveNode(binding);
            }

            return registered;
        }

        /// <summary>
        /// 清空所有红点链路、节点及UI注册关系
        /// </summary>
        public void Clear()
        {
            m_dirtyTargets.Clear();

            foreach (var target in m_bindings.Keys.ToArray())
            {
                var binding = m_bindings[target];
                
                binding.Registration.Clear();
                //UI已经销毁或没有红点实例
                if (target == null || binding.RedDotImage == null)
                {
                    m_bindings.Remove(target);
                    continue;
                }
                binding.RedDotImage.enabled = false;
                m_dirtyTargets.Add(target);
            }

            m_chains.Clear();
            m_nodes.Clear();
            m_dynamicEdges.Clear();
            m_ancestorBuffer.Clear();
        }

        /// <summary>
        /// 处理红点显示与隐藏
        /// </summary>
        private void RefreshBinding(RectTransform target, RedDotBinding binding)
        {
            bool show = HasActiveNode(binding);
            if(!show)
            {
                if (binding.RedDotImage == null) return;
                Image img = binding.RedDotImage;

                binding.RedDotImage = null;
                PoolManager.Instance.ReleaseGameObject<Image>(img);
                return;
            }

            if (binding.RedDotImage != null)
            {
                binding.RedDotImage.enabled = true;
                return;
            }
            Image dot = PoolManager.Instance.GetGameObject<Image>(m_redDotPrefab.gameObject.GetInstanceID());

            if(dot == null)
            {
                Debug.LogError("红点对象池不存在");
                return;
            }

            dot.enabled = true;
            binding.RedDotImage = dot;

            RectTransform rect = dot.rectTransform;
            rect.SetParent(target, false);

            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;

            rect.sizeDelta = m_redDotPrefab.rectTransform.sizeDelta;

            rect.anchoredPosition3D = new Vector3(-8f, -8f, 0);
            rect.SetAsLastSibling();

        }

        /// <summary>
        /// 尝试获取指定链路的具体节点
        /// </summary>
        private bool TryGetNode(string chainKey, int level,out RedDotNode node)
        {
            node = null;

            if(string.IsNullOrEmpty(chainKey))
            {
                return false;
            }

            if(!m_chains.TryGetValue(chainKey, out var chain))
            {
                return false;
            }

            if(level < 1 || level > chain.Length)
            {
                return false;
            }

            node = chain[level - 1];
            return true;
        }

        /// <summary>
        /// 判断当前UI是否存在激活的红点节点
        /// </summary>
        private bool HasActiveNode(RedDotBinding binding)
        {
            foreach (var node in binding.Registration.Values)
            {
                if (node.IsActive)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
