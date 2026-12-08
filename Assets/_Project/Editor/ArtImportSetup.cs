using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Phase 10-A Art 가져오기(Import) 설정 메뉴: Tools > Math Roguelike > Setup Phase10 Art Import
/// (.meta 파일을 직접 편집하지 않고, 이 메뉴가 TextureImporter 설정을 바꾸면 Unity가 .meta를 저장한다)
///
///  왜 필요한가?
///  - 프로젝트가 2D 모드라서 PNG가 Sprite Mode = Multiple 로 가져와졌고,
///    투명한 가장자리가 자동으로 잘린 스프라이트가 만들어졌다 (예: 512×768 → 506×765)
///  - 이러면 카드 프레임·이름 띠·아이콘 위치가 어긋나므로 Single(이미지 전체 = 스프라이트 1개)로 바꾼다
///
///  대상: 아래 TargetPaths 의 Phase 9 Art PNG 17개만 (폴더 검색으로 대상을 늘리지 않는다)
///  설정: Sprite / Single / 밉맵 끔 / 알파 = 투명 / 피벗 가운데 / Max Size = 원본보다 크거나 같은 가장 작은 2의 거듭제곱
///  건드리지 않는 것: Pixels Per Unit(기본 100), 압축 품질, 이미지 파일 자체
///  여러 번 실행해도 결과는 같다 (이미 같은 설정이면 다시 가져오지 않는다).
/// </summary>
public static class ArtImportSetup
{
    private const string LogPrefix = "[ArtImportSetup] ";

    // 설정을 바꿀 파일 17개 (고정 목록)
    private static readonly string[] TargetPaths =
    {
        // 카드 프레임·이름 띠
        "Assets/_Project/Art/Cards/Frames/CardFrame_Common.png",
        "Assets/_Project/Art/Cards/Frames/CardFrame_Rare.png",
        "Assets/_Project/Art/Cards/Frames/CardFrame_Legendary.png",
        "Assets/_Project/Art/Cards/Frames/CardNameBanner.png",
        // 카드 그림
        "Assets/_Project/Art/Cards/Art/Card_MathMultiply.png",
        // 적 행동 예고 아이콘
        "Assets/_Project/Art/Icons/Intent/Intent_Attack.png",
        "Assets/_Project/Art/Icons/Intent/Intent_Defend.png",
        "Assets/_Project/Art/Icons/Intent/Intent_SelfBuff.png",
        "Assets/_Project/Art/Icons/Intent/Intent_AllyBuff.png",
        "Assets/_Project/Art/Icons/Intent/Intent_AllyHeal.png",
        // 카드 종류 아이콘
        "Assets/_Project/Art/Icons/CardType/CardType_Attack.png",
        "Assets/_Project/Art/Icons/CardType/CardType_Defend.png",
        "Assets/_Project/Art/Icons/CardType/CardType_Buff.png",
        "Assets/_Project/Art/Icons/CardType/CardType_Special.png",
        // 마법진·적·배경
        "Assets/_Project/Art/MagicCircles/MagicCircle_Geometric.png",
        "Assets/_Project/Art/Enemies/Enemy_Slime.png",
        "Assets/_Project/Art/Backgrounds/Background_Battle01.png",
    };

    [MenuItem("Tools/Math Roguelike/Setup Phase10 Art Import")]
    public static void Setup()
    {
        int okCount = 0;
        int failCount = 0;
        int missingCount = 0;

        foreach (string path in TargetPaths)
        {
            // 1) 파일의 가져오기 설정(TextureImporter)을 가져온다. 파일이 없으면 null
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning(LogPrefix + "없음: " + path + " (건너뜀)");
                missingCount++;
                continue; // 중단하지 않고 다음 파일로
            }

            // 2) 원본 PNG의 실제 픽셀 크기를 읽는다 (가져오기 설정으로 줄어들기 전의 크기)
            importer.GetSourceTextureWidthAndHeight(out int sourceWidth, out int sourceHeight);

            // 3) Max Size 계산: 원본의 가로·세로 중 큰 값 이상인 가장 작은 2의 거듭제곱
            //    (Max Size가 원본보다 작으면 Unity가 이미지를 줄여 버리므로, 원본이 그대로 들어가는 크기를 고른다)
            //    예: 128→128, 364→512, 656→1024, 1920→2048
            int targetMaxSize = Mathf.Min(Mathf.NextPowerOfTwo(Mathf.Max(sourceWidth, sourceHeight)), 16384);

            // 4) 이미 원하는 설정이면 다시 가져오지 않는다 (재실행해도 안전)
            if (NeedsChange(importer, targetMaxSize))
            {
                ApplySettings(importer, targetMaxSize);

                // 설정을 .meta에 저장하고 이미지를 다시 가져온다 (.meta는 Unity가 직접 쓴다)
                importer.SaveAndReimport();
                Debug.Log(LogPrefix + "변경: " + path + " (원본 " + sourceWidth + "×" + sourceHeight + ", Max Size " + targetMaxSize + ")");
            }
            else
            {
                Debug.Log(LogPrefix + "변경 없음: " + path);
            }

            // 5) 결과 검증: 스프라이트가 1개이고, 그 영역이 이미지 전체인지 확인
            if (Verify(path))
            {
                okCount++;
            }
            else
            {
                failCount++;
            }
        }

        Debug.Log(LogPrefix + "끝: OK " + okCount + " / FAIL " + failCount + " / 없음 " + missingCount);
    }

    /// <summary>
    /// 현재 설정이 목표 설정과 하나라도 다르면 true
    /// </summary>
    private static bool NeedsChange(TextureImporter importer, int targetMaxSize)
    {
        // 피벗(스프라이트의 기준점) 정렬 값은 TextureImporterSettings 안에 있다
        TextureImporterSettings settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);

        return importer.textureType != TextureImporterType.Sprite
            || importer.spriteImportMode != SpriteImportMode.Single
            || importer.mipmapEnabled
            || !importer.alphaIsTransparency
            || importer.maxTextureSize != targetMaxSize
            || settings.spriteAlignment != (int)SpriteAlignment.Center;
    }

    /// <summary>
    /// 목표 설정을 적용한다. (Pixels Per Unit, 압축 품질 등 나머지 값은 건드리지 않는다)
    /// </summary>
    private static void ApplySettings(TextureImporter importer, int targetMaxSize)
    {
        // Sprite (2D and UI): UI Image에서 쓸 수 있는 형식
        importer.textureType = TextureImporterType.Sprite;

        // Single: 이미지 전체를 스프라이트 1개로 만든다 (투명 가장자리 자동 잘림 없음)
        importer.spriteImportMode = SpriteImportMode.Single;

        // 밉맵: 멀리서 볼 때 쓰는 작은 사본. 2D UI에는 필요 없고 흐려질 수 있어서 끈다
        importer.mipmapEnabled = false;

        // 투명한 부분의 가장자리 색이 번지지 않게 한다
        importer.alphaIsTransparency = true;

        // 원본 크기가 줄어들지 않는 Max Size
        importer.maxTextureSize = targetMaxSize;

        // 피벗을 가운데로 (설정 묶음을 읽고 → 바꾸고 → 다시 넣는다)
        TextureImporterSettings settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Center;
        settings.spritePivot = new Vector2(0.5f, 0.5f);
        importer.SetTextureSettings(settings);
    }

    /// <summary>
    /// 가져온 결과 확인: 스프라이트가 정확히 1개이고 영역이 (0, 0, 가로, 세로) 전체면 OK
    /// </summary>
    private static bool Verify(string path)
    {
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture == null)
        {
            Debug.LogError(LogPrefix + "FAIL: " + path + " — 텍스처를 불러오지 못함");
            return false;
        }

        // 이 파일 안에 들어 있는 스프라이트를 모두 모은다 (Multiple이면 여러 개일 수 있다)
        List<Sprite> sprites = new List<Sprite>();
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            if (asset is Sprite sprite)
            {
                sprites.Add(sprite);
            }
        }

        Rect fullRect = new Rect(0, 0, texture.width, texture.height);

        if (sprites.Count != 1)
        {
            Debug.LogError(LogPrefix + "FAIL: " + path + " — 스프라이트 " + sprites.Count + "개 (1개여야 함)");
            return false;
        }

        if (sprites[0].rect != fullRect)
        {
            Debug.LogError(LogPrefix + "FAIL: " + path + " — 스프라이트 영역 " + sprites[0].rect + " / 이미지 전체 " + fullRect);
            return false;
        }

        Debug.Log(LogPrefix + "OK: " + path + " (" + texture.width + "×" + texture.height + ")");
        return true;
    }
}
