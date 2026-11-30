using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Systems
{
    // 대사 한 줄. 오프닝 시트와 일반 대화 시트의 행을 모두 이 형태로 바꿔서 쓴다.
    [Serializable]
    public struct DialogueLine
    {
        public string id;
        public int order;
        [TextArea]
        public string text;
        // 표시할 이미지 번호. 없으면 -1
        public int imageNum;
        // 말하는 사람. 없으면 null (오프닝 나레이션 등)
        public string speaker;

        public DialogueLine(string id, int order, string text, int imageNum = -1, string speaker = null)
        {
            this.id = id;
            this.order = order;
            this.text = text;
            this.imageNum = imageNum;
            this.speaker = string.IsNullOrWhiteSpace(speaker) ? null : speaker;
        }
    }

    // 대화 진행 상태만 관리한다. UI는 참조하지 않는다.
    // UI는 이벤트를 구독해서 화면을 갱신하고, 입력이 들어오면 Next()를 호출한다.
    public class DialogueManager
    {
        // 오프닝 시트의 모든 행에 붙는 id
        public const string OpeningId = "OP";

        // 시트 SO 에셋 경로 (Resources 기준)
        const string DialoguesSOPath = "Data/Dialogues/Dialogues";

        // 대화가 시작될 때 (id)
        public event Action<string> OnDialogueStarted;
        // 표시할 대사가 바뀔 때 (첫 줄 포함)
        public event Action<DialogueLine> OnLineChanged;
        // 대화가 끝났을 때 (id)
        public event Action<string> OnDialogueEnded;

        // id -> order 순으로 정렬된 대사 목록
        readonly Dictionary<string, List<DialogueLine>> _dialogues = new();

        List<DialogueLine> _current;
        int _index = -1;

        public bool IsLoaded => _dialogues.Count > 0;
        public bool IsPlaying => _current != null;
        public string CurrentId { get; private set; }

        // Resources에서 시트 SO를 찾아 전체 대사를 불러온다.
        // Managers.Init()이 여러 번 불려도 진행 중인 대화가 끊기지 않도록, 이미 불러왔으면 아무것도 하지 않는다.
        public void Init()
        {
            if (IsLoaded)
                return;

            Init(Resources.Load<Dialogues>(DialoguesSOPath));
        }

        // 시트를 다시 페치한 뒤 강제로 다시 불러올 때 쓴다.
        public void Reload()
        {
            Init(Resources.Load<Dialogues>(DialoguesSOPath));
        }

        // 시트 SO를 직접 넘겨서 불러온다. 다시 부르면 기존 데이터를 지우고 새로 채운다.
        private void Init(Dialogues so)
        {
            if (IsPlaying)
                EndDialogue();

            _dialogues.Clear();

            if (so == null)
            {
                Debug.LogWarning($"[DialogueManager] Dialogues SO를 찾을 수 없습니다. (Resources/{DialoguesSOPath})");
                return;
            }

            var lines = new List<DialogueLine>();

            // 오프닝: 시트에 id가 없어도 모두 "OP"로 묶는다. imageNum이 0 이하면 이미지 없음
            if (so.OpeningList != null)
            {
                foreach (var row in so.OpeningList)
                    lines.Add(new DialogueLine(OpeningId, row.order, row.dialogue, row.imageNum > 0 ? row.imageNum : -1));
            }

            // 일반 대화: 시트에 order 열이 없으므로 시트의 행 순서를 order로 쓴다. 이미지 없음
            if (so.DialogueList != null)
            {
                for (int i = 0; i < so.DialogueList.Count; i++)
                {
                    var row = so.DialogueList[i];
                    lines.Add(new DialogueLine(row.id?.Trim(), i, row.dialogue, -1, row.speakerName));
                }
            }

            foreach (var group in lines.GroupBy(x => x.id ?? ""))
            {
                if (group.Key.Length == 0)
                {
                    Debug.LogWarning($"[DialogueManager] id가 비어 있는 대사 {group.Count()}줄을 건너뜁니다.");
                    continue;
                }

                _dialogues[group.Key] = group.OrderBy(x => x.order).ToList();
            }
        }

        public bool HasDialogue(string id)
        {
            return id != null && _dialogues.ContainsKey(id.Trim());
        }

        // id에 해당하는 대화를 처음부터 시작한다. 시작하지 못하면 false.
        public bool StartDialogue(string id)
        {
            string key = id?.Trim() ?? "";
            if (!_dialogues.TryGetValue(key, out var lines) || lines.Count == 0)
            {
                Debug.LogWarning($"[DialogueManager] id '{key}'에 해당하는 대사가 없습니다. Init()을 했는지, 시트의 id 열을 확인해주세요.");
                return false;
            }

            if (IsPlaying)
                EndDialogue();

            _current = lines;
            _index = 0;
            CurrentId = key;
            OnDialogueStarted?.Invoke(key);
            OnLineChanged?.Invoke(_current[_index]);

            Managers.Input.OnInteractPerformed -= HandleNextInput;
            Managers.Input.OnInteractPerformed += HandleNextInput;
            return true;
        }

        // 다음 대사로 넘어간다. 마지막 대사였으면 대화를 끝낸다.
        public void Next()
        {
            if (!IsPlaying)
                return;

            _index++;
            if (_index >= _current.Count)
            {
                EndDialogue();
                return;
            }

            OnLineChanged?.Invoke(_current[_index]);
        }

        private void HandleNextInput()
        {
            if (IsPlaying)
                Next();
        }

        // 대화를 즉시 끝낸다. (스킵 버튼, 씬 전환 등)
        public void EndDialogue()
        {
            if (!IsPlaying)
                return;

            string id = CurrentId;
            _current = null;
            _index = -1;
            CurrentId = null;
            OnDialogueEnded?.Invoke(id);

            Managers.Input.OnInteractPerformed -= HandleNextInput;
        }
    }
}
