using UnityEngine;

public class FloatingTextPopup : MonoBehaviour
{
    private TextMesh textMesh;
    private float lifetime = 1.2f;
    private float timer;
    private Color startColor;

    public static void Spawn(Vector3 worldPos, string message, Color color)
    {
        GameObject obj = new GameObject("FloatingPopup");
        obj.transform.position = worldPos + Vector3.up * 1.1f;

        TextMesh tm = obj.AddComponent<TextMesh>();
        tm.text = message;
        tm.fontSize = 36;
        tm.characterSize = 0.08f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.fontStyle = FontStyle.Bold;
        tm.color = color;

        FloatingTextPopup popup = obj.AddComponent<FloatingTextPopup>();
        popup.textMesh = tm;
        popup.startColor = color;
    }

    void Update()
    {
        timer += Time.deltaTime;
        transform.position += Vector3.up * (1.2f * Time.deltaTime);

        float alpha = Mathf.Clamp01(1f - (timer / lifetime));
        textMesh.color = new Color(startColor.r, startColor.g, startColor.b, alpha);

        if (timer >= lifetime)
        {
            Destroy(gameObject);
        }
    }
}
