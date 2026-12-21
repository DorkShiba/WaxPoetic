using System.Collections;
using System.Collections.Generic;
using System;
using UnityEngine;
using Domain.Items;
using Domain.Player;

namespace Systems
{
    public class Managers : MonoBehaviour
    {
        #region Managers
        static Managers s_instance;
        static bool s_isQuitting = false;

        private static Managers Instance
        {
            get
            {
                if (s_isQuitting)
                    return null;
                Init();
                return s_instance;
            }
        }

        InputManager _input;
        public static InputManager Input { get { return Instance?._input; } }

        ResourceManager _resource = new();
        public static ResourceManager Resource { get { return Instance?._resource; } }

        SoundManager _sound = new();
        public static SoundManager Sound { get { return Instance?._sound; } }

        UIManager _ui = new();
        public static UIManager UI { get { return Instance?._ui; } }

        AnimationManager _animation = new();
        public static AnimationManager Animation { get { return Instance?._animation; } }

        DataManager _data = new();
        public static DataManager Data { get { return Instance?._data; } }

        public static Inventory Inventory { get; private set; } = new Inventory();

        SceneManager _scene = new();
        public static SceneManager Scene { get { return Instance?._scene; } }

        PoolingManager _pooling = new();
        public static PoolingManager Pooling { get { return Instance?._pooling; } }

        TimeTable _timeTable = new();
        public static TimeTable Table { get { return Instance?._timeTable; } }

        DialogueManager _dialogue = new();
        public static DialogueManager Dialogue { get { return Instance?._dialogue; } }

        #endregion

        internal static PlayerController ActivePlayer { get; set; }

        public static PlayerController Player {
            get
            {
                GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
                if (playerObj != null)
                {
                    return playerObj.GetComponent<PlayerController>();
                }
                return null;
            }
        }

        void Awake()
        {
            Init();
        }

        private void OnDestroy()
        {
            if (s_instance == this)
            {
                s_isQuitting = true;
            }
        }

        private void OnApplicationQuit()
        {
            s_isQuitting = true;
        }

        void Update()
        {
            if (_input != null)
                _input.OnUpdate();
        }

        internal static void Init()
        {
            if (s_isQuitting || !Application.isPlaying)
                return;

            if (s_instance == null)
            {
                GameObject go = GameObject.Find("@Managers");
                if (go == null)
                {
                    go = new GameObject("@Managers");
                    go.AddComponent<Managers>();
                }

                DontDestroyOnLoad(go);
                s_instance = go.GetComponent<Managers>();

                s_instance._input = new InputManager();
            }

            s_instance._pooling.Init();
            s_instance._sound.Init();
            s_instance._scene.Init();
            s_instance._dialogue.Init();
        }

        public static Coroutine StartCoroutineManager(Func<IEnumerator> func) {
            return Instance.StartCoroutine(func());
        }

        public static Coroutine StartCoroutineManager<T>(Func<T, IEnumerator> func, T t) {
            return Instance.StartCoroutine(func(t));
        }

        public static void StopCoroutineManager(Coroutine coroutine) {
            Instance.StopCoroutine(coroutine);
        }

        public static IEnumerator WaitForSeconds((float seconds, Action callback) args) {
            yield return new WaitForSeconds(args.seconds);
            args.callback?.Invoke();
        }
    }
}
