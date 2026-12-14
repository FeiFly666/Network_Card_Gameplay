using System.Collections.Generic;
public class AOTGenericReferences : UnityEngine.MonoBehaviour
{

    // {{ AOT assemblies
    public static readonly IReadOnlyList<string> PatchedAOTAssemblyList = new List<string>
    {
        "Common.dll",
        "DOTween.dll",
        "System.Core.dll",
        "UnityEngine.CoreModule.dll",
        "mscorlib.dll",
    };
    // }}

    // {{ constraint implement type
    // }} 

    // {{ AOT generic types
    // Common.Singleton<object>
    // System.Action<Assets.Scripts.UI.Chat.UIGlobalMessageItem.Row>
    // System.Action<UnityEngine.Vector2Int>
    // System.Action<byte>
    // System.Action<int,float,int>
    // System.Action<int,object>
    // System.Action<int>
    // System.Action<long,object>
    // System.Action<long>
    // System.Action<object,byte>
    // System.Action<object,object,long,byte,byte>
    // System.Action<object,object>
    // System.Action<object>
    // System.Collections.Generic.ArraySortHelper<Assets.Scripts.UI.Chat.UIGlobalMessageItem.Row>
    // System.Collections.Generic.ArraySortHelper<UnityEngine.Vector2Int>
    // System.Collections.Generic.ArraySortHelper<int>
    // System.Collections.Generic.ArraySortHelper<object>
    // System.Collections.Generic.Comparer<Assets.Scripts.UI.Chat.UIGlobalMessageItem.Row>
    // System.Collections.Generic.Comparer<UnityEngine.Vector2>
    // System.Collections.Generic.Comparer<UnityEngine.Vector2Int>
    // System.Collections.Generic.Comparer<int>
    // System.Collections.Generic.Comparer<object>
    // System.Collections.Generic.Dictionary.Enumerator<long,object>
    // System.Collections.Generic.Dictionary.Enumerator<object,UnityEngine.Color>
    // System.Collections.Generic.Dictionary.Enumerator<object,object>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<long,object>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<object,UnityEngine.Color>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<object,object>
    // System.Collections.Generic.Dictionary.KeyCollection<long,object>
    // System.Collections.Generic.Dictionary.KeyCollection<object,UnityEngine.Color>
    // System.Collections.Generic.Dictionary.KeyCollection<object,object>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<long,object>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<object,UnityEngine.Color>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<object,object>
    // System.Collections.Generic.Dictionary.ValueCollection<long,object>
    // System.Collections.Generic.Dictionary.ValueCollection<object,UnityEngine.Color>
    // System.Collections.Generic.Dictionary.ValueCollection<object,object>
    // System.Collections.Generic.Dictionary<long,object>
    // System.Collections.Generic.Dictionary<object,UnityEngine.Color>
    // System.Collections.Generic.Dictionary<object,object>
    // System.Collections.Generic.EqualityComparer<UnityEngine.Color>
    // System.Collections.Generic.EqualityComparer<UnityEngine.Vector2>
    // System.Collections.Generic.EqualityComparer<long>
    // System.Collections.Generic.EqualityComparer<object>
    // System.Collections.Generic.ICollection<Assets.Scripts.UI.Chat.UIGlobalMessageItem.Row>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<object,UnityEngine.Color>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.ICollection<UnityEngine.Vector2Int>
    // System.Collections.Generic.ICollection<int>
    // System.Collections.Generic.ICollection<object>
    // System.Collections.Generic.IComparer<Assets.Scripts.UI.Chat.UIGlobalMessageItem.Row>
    // System.Collections.Generic.IComparer<UnityEngine.Vector2Int>
    // System.Collections.Generic.IComparer<int>
    // System.Collections.Generic.IComparer<object>
    // System.Collections.Generic.IEnumerable<Assets.Scripts.UI.Chat.UIGlobalMessageItem.Row>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<int,object>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<object,UnityEngine.Color>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.IEnumerable<UnityEngine.Vector2Int>
    // System.Collections.Generic.IEnumerable<int>
    // System.Collections.Generic.IEnumerable<object>
    // System.Collections.Generic.IEnumerator<Assets.Scripts.UI.Chat.UIGlobalMessageItem.Row>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<int,object>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<long,object>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<object,UnityEngine.Color>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.IEnumerator<UnityEngine.Vector2Int>
    // System.Collections.Generic.IEnumerator<int>
    // System.Collections.Generic.IEnumerator<object>
    // System.Collections.Generic.IEqualityComparer<long>
    // System.Collections.Generic.IEqualityComparer<object>
    // System.Collections.Generic.IList<Assets.Scripts.UI.Chat.UIGlobalMessageItem.Row>
    // System.Collections.Generic.IList<UnityEngine.Vector2Int>
    // System.Collections.Generic.IList<int>
    // System.Collections.Generic.IList<object>
    // System.Collections.Generic.IReadOnlyCollection<object>
    // System.Collections.Generic.IReadOnlyList<object>
    // System.Collections.Generic.KeyValuePair<int,object>
    // System.Collections.Generic.KeyValuePair<long,object>
    // System.Collections.Generic.KeyValuePair<object,UnityEngine.Color>
    // System.Collections.Generic.KeyValuePair<object,object>
    // System.Collections.Generic.List.Enumerator<Assets.Scripts.UI.Chat.UIGlobalMessageItem.Row>
    // System.Collections.Generic.List.Enumerator<UnityEngine.Vector2Int>
    // System.Collections.Generic.List.Enumerator<int>
    // System.Collections.Generic.List.Enumerator<object>
    // System.Collections.Generic.List<Assets.Scripts.UI.Chat.UIGlobalMessageItem.Row>
    // System.Collections.Generic.List<UnityEngine.Vector2Int>
    // System.Collections.Generic.List<int>
    // System.Collections.Generic.List<object>
    // System.Collections.Generic.ObjectComparer<Assets.Scripts.UI.Chat.UIGlobalMessageItem.Row>
    // System.Collections.Generic.ObjectComparer<UnityEngine.Vector2>
    // System.Collections.Generic.ObjectComparer<UnityEngine.Vector2Int>
    // System.Collections.Generic.ObjectComparer<int>
    // System.Collections.Generic.ObjectComparer<object>
    // System.Collections.Generic.ObjectEqualityComparer<UnityEngine.Color>
    // System.Collections.Generic.ObjectEqualityComparer<UnityEngine.Vector2>
    // System.Collections.Generic.ObjectEqualityComparer<long>
    // System.Collections.Generic.ObjectEqualityComparer<object>
    // System.Collections.ObjectModel.ReadOnlyCollection<Assets.Scripts.UI.Chat.UIGlobalMessageItem.Row>
    // System.Collections.ObjectModel.ReadOnlyCollection<UnityEngine.Vector2Int>
    // System.Collections.ObjectModel.ReadOnlyCollection<int>
    // System.Collections.ObjectModel.ReadOnlyCollection<object>
    // System.Comparison<Assets.Scripts.UI.Chat.UIGlobalMessageItem.Row>
    // System.Comparison<UnityEngine.Vector2Int>
    // System.Comparison<int>
    // System.Comparison<object>
    // System.Func<int,UnityEngine.Vector2>
    // System.Predicate<Assets.Scripts.UI.Chat.UIGlobalMessageItem.Row>
    // System.Predicate<UnityEngine.Vector2Int>
    // System.Predicate<int>
    // System.Predicate<object>
    // System.ValueTuple<UnityEngine.Vector2,UnityEngine.Vector2>
    // UnityEngine.Events.InvokableCall<UnityEngine.Vector2>
    // UnityEngine.Events.InvokableCall<int>
    // UnityEngine.Events.UnityAction<UnityEngine.Vector2>
    // UnityEngine.Events.UnityAction<int>
    // UnityEngine.Events.UnityEvent<UnityEngine.Vector2>
    // UnityEngine.Events.UnityEvent<int>
    // }}

    public void RefMethods()
    {
        // object DG.Tweening.TweenSettingsExtensions.OnComplete<object>(object,DG.Tweening.TweenCallback)
        // object DG.Tweening.TweenSettingsExtensions.SetEase<object>(object,DG.Tweening.Ease)
        // object DG.Tweening.TweenSettingsExtensions.SetLink<object>(object,UnityEngine.GameObject)
        // object DG.Tweening.TweenSettingsExtensions.SetUpdate<object>(object,bool)
        // object[] System.Array.Empty<object>()
        // System.Collections.Generic.List<object> System.Linq.Enumerable.ToList<object>(System.Collections.Generic.IEnumerable<object>)
        // object& System.Runtime.CompilerServices.Unsafe.As<object,object>(object&)
        // System.Void* System.Runtime.CompilerServices.Unsafe.AsPointer<object>(object&)
        // object UnityEngine.Component.GetComponent<object>()
        // object UnityEngine.GameObject.GetComponent<object>()
        // bool UnityEngine.GameObject.TryGetComponent<object>(object&)
        // object UnityEngine.Object.Instantiate<object>(object,UnityEngine.Transform)
        // object UnityEngine.Object.Instantiate<object>(object,UnityEngine.Transform,bool)
    }
}
