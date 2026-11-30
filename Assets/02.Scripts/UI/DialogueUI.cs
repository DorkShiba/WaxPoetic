using Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    // 대화창. DialogueManager의 이벤트를 받아 화면만 갱신하고, 입력이 들어오면 Next()를 부른다.
    // 닫혀 있을 때도 이벤트를 받아야 하므로 오브젝트를 끄지 않고 CanvasGroup으로 숨긴다.
    [RequireComponent(typeof(CanvasGroup))]
    public class DialogueUI : BaseUI
    {
        private enum GameObjects
        {
            Dialogue_name
        }

        private enum Texts
        {
            dialogue_text,
            speaker_text
        }

        private CanvasGroup _canvasGroup;
        private GameObject _nameBox;
        private TMP_Text _speakerText;
        private TMP_Text _dialogueText;

        // 대화를 시작한 입력이 같은 프레임에 Next()까지 부르지 않도록 막는다
        private int _startedFrame = -1;
        // 대화창이 여러 개 있어도 한 프레임에 Next()는 한 번만 부른다
        private static int s_lastNextFrame = -1;
        private bool _initialized;

        public override void Init()
        {
            if (_initialized)
                return;
            _initialized = true;

            _canvasGroup = GetComponent<CanvasGroup>();

            Bind<GameObject>(typeof(GameObjects));
            Bind<TMP_Text>(typeof(Texts));

            _nameBox = Get<GameObject>((int)GameObjects.Dialogue_name);
            _speakerText = Get<TMP_Text>((int)Texts.speaker_text);
            _dialogueText = Get<TMP_Text>((int)Texts.dialogue_text);

            SetVisible(false);
        }

        private void Awake()
        {
            Init();
        }

        private void OnEnable()
        {
            DialogueManager dialogue = Managers.Dialogue;
            if (dialogue != null)
            {
                dialogue.OnDialogueStarted -= HandleDialogueStarted;
                dialogue.OnDialogueStarted += HandleDialogueStarted;
                dialogue.OnLineChanged -= HandleLineChanged;
                dialogue.OnLineChanged += HandleLineChanged;
                dialogue.OnDialogueEnded -= HandleDialogueEnded;
                dialogue.OnDialogueEnded += HandleDialogueEnded;
            }

            // 이미 진행 중인 대화가 있으면 바로 보여준다
            if (dialogue != null && dialogue.IsPlaying)
                SetVisible(true);
        }

        private void OnDisable()
        {
            DialogueManager dialogue = Managers.Dialogue;
            if (dialogue != null)
            {
                dialogue.OnDialogueStarted -= HandleDialogueStarted;
                dialogue.OnLineChanged -= HandleLineChanged;
                dialogue.OnDialogueEnded -= HandleDialogueEnded;
            }
        }

        public override void Open()
        {
            SetVisible(true);
        }

        public override void Close()
        {
            SetVisible(false);
        }

        private void HandleDialogueStarted(string id)
        {
            _startedFrame = Time.frameCount;
            Clear();
            Open();
        }

        private void HandleLineChanged(DialogueLine line)
        {
            // 화자가 없으면(오프닝 나레이션 등) 이름표를 숨긴다
            bool hasSpeaker = !string.IsNullOrEmpty(line.speaker);
            if (_nameBox != null)
                _nameBox.SetActive(hasSpeaker);
            if (_speakerText != null)
                _speakerText.text = hasSpeaker ? line.speaker : "";

            if (_dialogueText != null)
                _dialogueText.text = line.text;
        }

        private void HandleDialogueEnded(string id)
        {
            Clear();
            Close();
        }

        private void Clear()
        {
            if (_speakerText != null)
                _speakerText.text = "";
            if (_dialogueText != null)
                _dialogueText.text = "";
        }

        private void SetVisible(bool visible)
        {
            if (_canvasGroup == null)
                return;

            _canvasGroup.alpha = visible ? 1f : 0f;
            _canvasGroup.blocksRaycasts = visible;
            _canvasGroup.interactable = visible;
        }
    }
}
