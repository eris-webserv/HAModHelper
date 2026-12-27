using UnityEngine;
using UnityEngine.UI;
using UniverseLib;

namespace HAModHelper.GamePlugin.Menu.Systems;

internal static class PreflightInstalls
{
    internal static void Show(Transform root)
    {
        var panel = root.Find("Window").GetComponent<Image>();
        panel.sprite = RuntimeHelper.FindObjectsOfTypeAll<Sprite>().FirstOrDefault(s => s.name == "rounded-rect");
        panel.type = Image.Type.Sliced;
        panel.pixelsPerUnitMultiplier = 1.625f;
        panel.color = new Color(.1485f, .3189f, .4434f, .9f);

        var native = ResourceControl.Instance.LoadWindowSynchronously("FRIENDS-register").transform;
        var font = native.Find("button/Text").GetComponent<Text>().font;
        foreach (var text in panel.GetComponentsInChildren<Text>()) text.font = font;

        var source = native.Find("button/Image").GetComponent<Image>();
        var quit = panel.transform.Find("Quit").GetComponent<Button>();
        var face = quit.GetComponent<Image>();
        face.sprite = source.sprite;
        face.type = Image.Type.Sliced;
        face.pixelsPerUnitMultiplier = 4;
        RuntimeHelper.SetColorBlockAuto(quit, source.color);
        quit.GetComponent<Shadow>().effectColor = source.color * .47f;
        quit.onClick.AddListener((Action)MenuWindow.Quit);
    }
}
