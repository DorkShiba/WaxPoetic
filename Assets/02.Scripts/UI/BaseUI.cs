using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace UI {
    public abstract class BaseUI : MonoBehaviour, Interfaces.IBaseUI {
        protected Dictionary<Type, object[]> _objects = new Dictionary<Type, object[]>();
        public abstract void Init();

        public virtual void Open() { }
        public virtual void Close() { }

        public void setAnchoredPosition(Vector2 anchoredPosition)
        {
            RectTransform rectTransform = gameObject.GetComponent<RectTransform>();
            if (rectTransform != null)
            {
                rectTransform.anchoredPosition = anchoredPosition;
            }
        }

        protected void Bind<T>(Type type) where T : class {
            string[] names = Enum.GetNames(type);
            object[] objects = new object[names.Length];
            _objects.Add(typeof(T), objects);

            for (int i = 0; i < names.Length; i++) {
                if (typeof(T) == typeof(GameObject))
                    objects[i] = Util.FindChild(gameObject, names[i], true);
                else
                    objects[i] = Util.FindChild<Component>(gameObject, names[i], true)?.GetComponent<T>();

                if (objects[i] == null)
                    Debug.Log($"Failed to bind({names[i]})");
            }
        }

        protected T Get<T>(int idx) where T : class {
            object[] objects = null;
            if (_objects.TryGetValue(typeof(T), out objects) == false)
                return null;

            return objects[idx] as T;
        }

        public void BindEvent(
            Action<PointerEventData> clickAction = null,
            Action<PointerEventData> dragAction = null,
            Action<PointerEventData> enterAction = null,
            Action<PointerEventData> exitAction = null,
            Action<PointerEventData> downAction = null,
            Action<PointerEventData> upAction = null)
        {
            UI_EventHandler evt = gameObject.GetComponent<UI_EventHandler>();
            if (evt == null)
                evt = gameObject.AddComponent<UI_EventHandler>();

            if (clickAction != null)
            {
                evt.OnClickHandler -= clickAction;
                evt.OnClickHandler += clickAction;
            }

            if (downAction != null)
            {
                evt.OnDownHandler -= downAction;
                evt.OnDownHandler += downAction;
            }

            if (enterAction != null)
            {
                evt.OnEnterHandler -= enterAction;
                evt.OnEnterHandler += enterAction;
            }

            if (exitAction != null)
            {
                evt.OnExitHandler -= exitAction;
                evt.OnExitHandler += exitAction;
            }

            if (upAction != null)
            {
                evt.OnUpHandler -= upAction;
                evt.OnUpHandler += upAction;
            }

            if (dragAction != null)
            {
                evt.OnDragHandler -= dragAction;
                evt.OnDragHandler += dragAction;
            }
        }

        public void UnbindEvent(
            Action<PointerEventData> clickAction = null,
            Action<PointerEventData> dragAction = null,
            Action<PointerEventData> enterAction = null,
            Action<PointerEventData> exitAction = null,
            Action<PointerEventData> downAction = null,
            Action<PointerEventData> upAction = null)
        {
            UI_EventHandler evt = gameObject.GetComponent<UI_EventHandler>();
            if (evt == null)
                evt = gameObject.AddComponent<UI_EventHandler>();

            if (clickAction != null)
            {
                evt.OnClickHandler -= clickAction;
            }

            if (downAction != null)
            {
                evt.OnDownHandler -= downAction;
            }

            if (enterAction != null)
            {
                evt.OnEnterHandler -= enterAction;
            }

            if (exitAction != null)
            {
                evt.OnExitHandler -= exitAction;
            }

            if (upAction != null)
            {
                evt.OnUpHandler -= upAction;
            }

            if (dragAction != null)
            {
                evt.OnDragHandler -= dragAction;
            }
        }
    }
}
