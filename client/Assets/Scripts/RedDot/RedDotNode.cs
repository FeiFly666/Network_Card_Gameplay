using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace Assets.Scripts.RedDot
{
    public class RedDotNode
    {
        public string Key { get; private set; }
        public bool IsActive { get; internal set; }
        public bool SelfActive { get; internal set; }
        internal HashSet<RedDotNode> Children { get; set; } = new HashSet<RedDotNode>();
        internal HashSet<RedDotNode> Parents { get; set; } = new HashSet<RedDotNode>();
        internal HashSet<RectTransform> Targets { get; set; } = new HashSet<RectTransform>();
        public RedDotNode(string key)
        {
            this.Key = key;
        }
        internal void AddChild(RedDotNode node)
        {
            Children.Add(node);
            node.Parents.Add(this);
        }
        internal void CollectAncestors(HashSet<RedDotNode> result)
        {
            if (!result.Add(this)) return;
            foreach(RedDotNode node in Parents)
            {
                node.CollectAncestors(result);
            }
        }

    }
}
