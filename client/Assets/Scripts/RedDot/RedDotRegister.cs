using System;
using UnityEngine;

namespace Assets.Scripts.RedDot
{
    public class RedDotRegister : MonoBehaviour
    {
        public enum RegisterMode
        { 
            Static,
            Dynamic
        }
        [SerializeField] private RectTransform target;
        [SerializeField] private RegisterMode registerMode;
        [Tooltip("固定节点")]
        [SerializeField] private string nodeKey;
        //动态指定的节点Key
        private string m_dynamicKey;
        //当前实际注册成功的节点Key
        private string m_registeredKey;

        private void Awake()
        {
            if(target == null) target = transform as RectTransform;
            if(target == null) Debug.LogError("红点注册目标必须是RectTransform", this);
        }

        private void OnEnable()
        {
            RefreshRegistration();
        }
        private void OnDisable()
        {
            if (!string.IsNullOrEmpty(m_registeredKey))
            {
                RedDotSystem.Instance.UnRegister(m_registeredKey, target);
            }

            m_registeredKey = null;
            m_dynamicKey = null;
        }

        public void SetNodeKey(string newNodeKey)
        {
            if (registerMode != RegisterMode.Dynamic)
            {
                Debug.LogWarning("只有Dynamic模式可以调用SetNodeKey", this);
                return;
            }

            m_dynamicKey = newNodeKey;
            RefreshRegistration();
        }

        public void RefreshRegistration()
        {
            if (!isActiveAndEnabled || target == null) return;
            string key = registerMode == RegisterMode.Static ? nodeKey : m_dynamicKey;

            if(string.IsNullOrWhiteSpace(key) && m_registeredKey == null)
            {
                return;
            }

            bool success = RedDotSystem.Instance.Rebind(m_registeredKey, key, target);
            m_registeredKey = success ? key : null;

            if (!success && !string.IsNullOrWhiteSpace(key))
            {
                Debug.LogWarning($"红点节点注册失败，请检查节点是否已创建：{key}", this);
            }
        }
    }
}
