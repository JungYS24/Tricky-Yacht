using UnityEngine;
using TMPro;
using DG.Tweening;

public class GameOverPanelController : MonoBehaviour
{
    [Header("Text References")]
    public TextMeshProUGUI stageNumberText; // 분리된 스테이지 숫자 TMP
    public TextMeshProUGUI scoreText;       // 최종 점수 숫자 TMP

    [Header("Tween Settings")]
    [SerializeField] private float duration = 0.8f;

    private float currentDisplayedScore = 0f;
    private Tweener scoreTween;
    private EndingPanelSkin skin; // 결과 판의 새 모양(게임오버·클리어 공용)

    public void SetupGameOver(int reachedStage)
    {
        // 1. 패널 활성화
        gameObject.SetActive(true);

        EndingPanelSkin s = Skin();
        if (s != null) s.Show(Ui("UI_GAME_OVER", "게임 오버"), null, null, false);

        FillResult(reachedStage);
    }

    // 게임 클리어도 이 판을 같이 쓴다. message는 UI_GAME_CLEAR 문구(제목 / 축하 / 부제 여러 줄)다.
    // 새 모양을 입힐 수 없으면 false를 돌려주고, 부르는 쪽이 예전처럼 명판 글자에 문구를 통째로 넣는다.
    public bool SetupGameClear(int reachedStage, string message)
    {
        gameObject.SetActive(true);
        EndingPanelSkin s = Skin();
        if (s == null) return false;

        string plain = System.Text.RegularExpressions.Regex.Replace(message ?? string.Empty, "<[^>]+>", string.Empty);
        var lines = new System.Collections.Generic.List<string>();
        foreach (string line in plain.Split('\n'))
            if (line.Trim().Length > 0) lines.Add(line.Trim());
        string titleText = (lines.Count > 0 ? lines[0] : "GAME CLEAR").TrimEnd('!', '！'); // 명판에는 "GAME CLEAR" 한 줄
        string congratsText = lines.Count > 1 ? lines[1] : null;
        string subText = lines.Count > 2 ? string.Join("\n", lines.GetRange(2, lines.Count - 2)) : null;
        s.Show(titleText, congratsText, subText, true);

        FillResult(reachedStage);
        return true;
    }

    private EndingPanelSkin Skin()
    {
        if (skin == null)
        {
            skin = GetComponent<EndingPanelSkin>();
            if (skin == null) skin = gameObject.AddComponent<EndingPanelSkin>();
            skin.EnsureBuilt();
        }
        return skin.Ready ? skin : null;
    }

    private static string Ui(string key, string fallback)
    {
        return LocalizationManager.TryGetLocalized(LocalizationManager.UiTable, key, out string value) ? value : fallback;
    }

    // 도달 스테이지와 점수 카운팅(게임오버·클리어 공통)
    private void FillResult(int reachedStage)
    {
        if (scoreTween != null && scoreTween.IsActive())
        {
            scoreTween.Kill();
        }

        // 2. 도달 스테이지 숫자 세팅 (순수 정수 데이터만)
        if (stageNumberText != null)
        {
            stageNumberText.text = reachedStage.ToString();
        }

        // 3. 점수 계산 : 스테이지 * 랜덤 수 (55 ~ 88 사이의 자연수)
        int randomFactor = Random.Range(55, 89);
        int targetScore = reachedStage * randomFactor;

        currentDisplayedScore = 0f;
        if (scoreText != null)
        {
            scoreText.text = "0";
        }

        // 실시간 카운팅 연출
        scoreTween = DOVirtual.Float(0f, targetScore, duration, (value) =>
        {
            currentDisplayedScore = value;

            if (scoreText != null)
            {
                scoreText.text = Mathf.FloorToInt(currentDisplayedScore).ToString();
            }
        })
        .SetEase(Ease.OutQuad) 
        .SetUpdate(true);  

        GameLog.Log($"[GameOver] 연출 시작 - 목표 점수: {targetScore} (가중치: x{randomFactor})");
    }

    // 오브젝트가 파괴될 때 메모리 누수 방지
    private void OnDestroy()
    {
        if (scoreTween != null && scoreTween.IsActive())
        {
            scoreTween.Kill();
        }
    }
}