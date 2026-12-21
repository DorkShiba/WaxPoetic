using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Interfaces
{
    /// <summary>
    /// Implemented by objects collected automatically upon collision overlap (e.g., Coins, Potions).
    /// </summary>
    public interface IBaseUI
    {
        public GameObject gameObject { get; }
        public Transform transform { get; }

        public abstract void Init();
        public virtual void Open() { }
        public virtual void Close() { }
        public void setAnchoredPosition(Vector2 anchoredPosition);
        public void BindEvent(
            Action<PointerEventData> clickAction = null,
            Action<PointerEventData> dragAction = null,
            Action<PointerEventData> enterAction = null,
            Action<PointerEventData> exitAction = null,
            Action<PointerEventData> downAction = null,
            Action<PointerEventData> upAction = null);
        public void UnbindEvent(
            Action<PointerEventData> clickAction = null,
            Action<PointerEventData> dragAction = null,
            Action<PointerEventData> enterAction = null,
            Action<PointerEventData> exitAction = null,
            Action<PointerEventData> downAction = null,
            Action<PointerEventData> upAction = null);
    }
}
