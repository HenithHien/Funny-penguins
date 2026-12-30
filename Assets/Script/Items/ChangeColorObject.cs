
using UnityEngine;
using System.Collections;

public class SpriteColorChange : MonoBehaviour
{
    [Header("Sprite")]
    public SpriteRenderer targetSprite;

    [Header("Color Settings")]
    public Color targetColor = Color.cyan;
    public float changeDuration = 1f;
    public float waitDuration = 0f;

    private Color originalColor;
    private Coroutine colorCoroutine;

    void Start()
    {
        if (targetSprite == null)
            targetSprite = GetComponent<SpriteRenderer>();

        if (targetSprite == null)
        {
            Debug.LogError("Không tìm thấy SpriteRenderer!");
            return;
        }

        originalColor = targetSprite.color;

        colorCoroutine = StartCoroutine(ColorLoop());
    }

    IEnumerator ColorLoop()
    {
        while (true)
        {
            // Chuyển từ màu gốc sang màu mới
            yield return StartCoroutine(
                ChangeColor(originalColor, targetColor)
            );

            yield return new WaitForSeconds(waitDuration);

            // Chuyển từ màu mới về màu gốc
            yield return StartCoroutine(
                ChangeColor(targetColor, originalColor)
            );

            yield return new WaitForSeconds(waitDuration);
        }
    }

    IEnumerator ChangeColor(Color startColor, Color endColor)
    {
        float timer = 0f;

        if (changeDuration <= 0f)
        {
            targetSprite.color = endColor;
            yield break;
        }

        while (timer < changeDuration)
        {
            timer += Time.deltaTime;

            float t = Mathf.Clamp01(timer / changeDuration);

            targetSprite.color = Color.Lerp(
                startColor,
                endColor,
                t
            );

            yield return null;
        }

        targetSprite.color = endColor;
    }

    public void StopColorChange()
    {
        if (colorCoroutine != null)
        {
            StopCoroutine(colorCoroutine);
            colorCoroutine = null;
        }
    }
}
