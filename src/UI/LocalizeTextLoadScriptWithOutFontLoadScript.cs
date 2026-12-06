using Assets.Scripts.UI.Utils;
using UnityEngine;

public class LocalizeTextLoadScriptWithOutFontLoadScript : MonoBehaviour, ILanguageLinkedData, IObserver
{
    public UnityEngine.UI.Text Text
    {
        get
        {
            return transform.gameObject.GetComponent<UnityEngine.UI.Text>();
        }
    }

    private void Start()
    {
        this.SetText();
        if (!this.init)
        {
            this.init = true;

        }
    }

    public void SetText()
    {
        if (this.id == string.Empty)
        {
            return;
        }
        string text = LocalizeTextDataModel.instance.GetText(this.id);
        this.Text.text = text;
    }

    public void SetText(string id)
    {
        this.id = id;
        this.SetText();
    }

    public void SetTextForcely(string text)
    {
        this.Text.text = text;
        this.init = true;
    }

    private void OnEnable()
    {
        Notice.instance.Observe(NoticeName.LanaguageChange, this);
    }

    private void OnDisable()
    {
        Notice.instance.Remove(NoticeName.LanaguageChange, this);
    }

    public void OnLanguageChanged()
    {
        this.SetText();
    }

    public void OnNotice(string notice, params object[] param)
    {
        if (notice == NoticeName.LanaguageChange)
        {
            this.OnLanguageChanged();
        }
    }

    public string id = string.Empty;
    private bool init;
}
