using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>You must approach through `GoogleSheetManager.SO<Dialogues>()`</summary>
public class Dialogues : ScriptableObject
{
	public List<Opening> OpeningList;
	public List<Dialogue> DialogueList;
}

[Serializable]
public class Opening
{
	public int order;
	[TextArea(3, 10)] public string dialogue;
	public int imageNum;
}

[Serializable]
public class Dialogue
{
	public string id;
	[TextArea(3, 10)] public string dialogue;
	public string speakerName;
}

