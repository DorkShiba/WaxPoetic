using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Domain.Player;
using UI;

namespace Systems
{
    public class SceneManager
    {
        public Scene CurrentScene { get => currentScene; }

        private Scene currentScene;

        public event Action<Scene, LoadSceneMode> OnSceneLoadedEvent;

        internal void Init()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }

        // 대화창을 쓰는 씬
        const string OpeningSceneName = "02_Opening";
        const string MainSceneName = "12_Main";
        const string DialogueUIPath = "Prefabs/UI/Dialogue_box";

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            //if (scene.name == OpeningSceneName)
            //{
            //    if (LoadDialogueUI() != null)
            //        Managers.Dialogue.StartDialogue(DialogueManager.OpeningId);
            //}
            //else if (scene.name == MainSceneName)
            //{
            //    LoadDialogueUI();
            //}
        }

        //// 대화창 프리팹을 UI 루트 아래에 만든다. 씬에 이미 대화창이 있으면(직접 배치한 것 포함) 그걸 쓴다.
        //public DialogueUI LoadDialogueUI()
        //{
        //    DialogueUI ui = UnityEngine.Object.FindAnyObjectByType<DialogueUI>(FindObjectsInactive.Include);
        //    if (ui != null)
        //        return ui;

        //    Transform root = Managers.UI.Root;

        //    GameObject prefab = Managers.Resource.Load<GameObject>(DialogueUIPath);
        //    if (prefab == null)
        //    {
        //        Debug.LogError($"[SceneManager] 대화창 프리팹이 없습니다. (Resources/{DialogueUIPath})");
        //        return null;
        //    }

        //    GameObject go = UnityEngine.Object.Instantiate(prefab, root, false);
        //    go.name = prefab.name;

        //    ui = go.GetComponent<DialogueUI>();
        //    if (ui == null)
        //        ui = go.AddComponent<DialogueUI>();

        //    return ui;
        //}

        public void LoadScene(string sceneName, LoadSceneMode mode = LoadSceneMode.Single, Action callback = null)
        {
            currentScene = UnityEngine.SceneManagement.SceneManager.GetSceneByName(sceneName);
            Managers.StartCoroutineManager(LoadSceneCoroutine, (sceneName, mode, callback));
            OnSceneLoadedEvent?.Invoke(currentScene, mode);
        }

        private IEnumerator LoadSceneCoroutine((string sceneName, LoadSceneMode mode, Action callback) args)
        {
            AsyncOperation asyncOper = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(args.sceneName, args.mode);
            while (!asyncOper.isDone)
            {
                yield return null;
            }

            args.callback?.Invoke();
        }

        public void UnloadScene(string sceneName, Action callback = null)
        {
            Managers.StartCoroutineManager(UnloadSceneCoroutine, (sceneName, callback));
        }

        private IEnumerator UnloadSceneCoroutine((string sceneName, Action callback) args)
        {
            AsyncOperation asyncOper = UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(args.sceneName);
            while (!asyncOper.isDone)
            {
                yield return null;
            }
            
            args.callback?.Invoke();
        }
    }
}