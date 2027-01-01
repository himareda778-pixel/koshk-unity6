# الكشك — مشروع Unity 6

لعبة الكشك: إنت واقف جوه الكشك، بتاخد الطلب، بتقلي الفلافل، بتسلم، و بتاخد الفلوس.

## 1. المتطلبات

- **Unity 6000.7.1f1** بالظبط. النسخة متثبتة في `ProjectSettings/ProjectVersion.txt`، و لو فتحت المشروع بنسخة أقدم Unity هيرفض أو هيعمل ترقية.
- الحزم متثبتة في `Packages/manifest.json` و مش هتتغير لوحدها:
  - `com.unity.render-pipelines.universal` **17.7.0**
  - `com.unity.render-pipelines.core` **17.7.0**
  - `com.unity.shadergraph` **17.7.0**
  - `com.unity.ugui` **2.0.0** (و معاها TextMeshPro)
- مفيش حزمة خارجية مطلوبة، و مفيش ملفات محتاجة تنزيل يدوي.

## 2. افتح المشروع

1. Unity Hub → **Add** → **Add project from disk** → اختار مجلد المشروع (اللي فيه `Assets` و `ProjectSettings`).
2. اتأكد إن النسخة المختارة **6000.7.1f1**، و اضغط فتح.
3. استنى أول فتح يخلص. الـPackage Manager هينزّل URP و التبعية بتاعتها مرة واحدة.
4. المشهد جاهز في المشروع: `Assets/Scenes/Kiosk.unity`، و مسجّل في Build Settings. أول فتح بيفتحه لوحده و بيسجّل `[koshk] opened Assets/Scenes/Kiosk.unity — press Play.`
5. برضه أول فتح بيجهّز حاجة تانية لوحده: ملف الـURP. هتلاقي في الـConsole السطر `[koshk] created Assets/Settings/KioskURP.asset` — الملف بيتعمل بالـAPI بتاع المحرر، و بيتربط في Graphics settings و في كل quality level، و بيحوّل الـColor Space لـLinear و الـInput Handling لـInput Manager.

ملف الـURP مش موجود في الريبو عن قصد: بيتعمل من الـAPI بتاع المحرر، عشان ملف مكتوب بالإيد فيه GUID غلط هو أسرع طريقة إن المشروع ما يفتحش. المشهد نفسه موجود في الريبو، بس مبني من نفس قالب المشهد اللي جوه المحرر (Tools/Package/make_scene.py) عشان الـsettings blocks و الـcomponents تبقى بتاعة نفس النسخة.

## 3. شغّل

المشهد `Assets/Scenes/Kiosk.unity` بيفتح لوحده. اضغط **Play**.

## 4. التحكم

- **الماوس / اللمس** على القلاية: بيبدأ القلي، و ضغطة تانية بتطلّعه من الزيت. الضغطة بتتحسب بس لو الشعاع من الكاميرا لمس القلاية فعلاً.
- **F2** أو **زرار الجودة** اللي على الشمال: بيغيّر مستوى الجودة.

## 5. زرار الجودة و الدقة

زرار واحد، تلات مستويات، و كل مستوى بيغيّر الدقة و الجودة مع بعض. الافتراضي **متوسط**.

| المستوى | الدقة | الدقة الداخلية | الظلال | التكستشر | MSAA | الفريمات |
|---|---|---|---|---|---|---|
| منخفض | 1280×720 | 1088×612 | 15 م / 1024 | نص الدقة | 0 | 30 |
| متوسط | 1600×900 | 1440×810 | 25 م / 2048 | كاملة | 2 | 60 |
| عالي | 1920×1080 | 1920×1080 | 40 م / 4096 | كاملة | 4 | 60 |

الضغطة بتطبّق فعلاً على المحرك: `Screen.SetResolution` للدقة، و `QualitySettings` للظلال و التكستشر و الـMSAA و الأنيزو، و `Application.targetFrameRate` للفريمات، و `renderScale` على URP asset للدقة الداخلية.

## 6. اللوج

**Window → General → Console**. كل ضغطة بتكتب سطر زي:

```
[kiosk] quality -> Medium 1600x900 (internal 1440x810, render scale 0.90), shadows 25m/2/2048, texture mip limit 0, msaa 2, aniso 4, 60 fps
```

و سطر تاني وقت التشغيل بيقول الـinput module اللي اتستخدم، و تحذير لو مفيش URP asset.

## 7. التقرير اللي بيطلع أول ما تشغّل

أول ما تدوس Play، اللعبة بتطبع بلوك واحد في الـConsole بيقول هي شايفة إيه. الأرقام اللي تحت مثال للشكل مش قيم متوقعة: اللي عندك هيختلف حسب المشهد و نسخة المحرك.

```
[kiosk] ===== self test =====
[kiosk] unity 6000.7.1f1  ·  urp 17.7.0  ·  1280x720  ·  0 quality level
[kiosk] parts 138  ·  triangles 53418  ·  materials 61
[kiosk] material kiosk-wood#...  rgb(115,84,51)
[kiosk] arabic sprites 28  ·  atlas 2048x1274
[kiosk] hud present
[kiosk] quality tier Medium (متوسط)  1600x900 @ scale 0.90  ·  shadows 25m/2/2048  ·  msaa 2  ·  60 fps
[kiosk] event system present  ·  pointer surface present
[kiosk] urp asset assigned  ·  render scale 0.90
[kiosk] camera (-0.30, 1.80, 0.26) fov 68
[kiosk] loop CustomerAtCounter  ·  customer 1 of 12  ·  order طعمية x1  ·  clock 08:00
[kiosk] =====================
[kiosk] self test passed: nothing missing, nothing zero. Copy this block if the game looks wrong.
```

و لو حاجة ناقصة، بيطلع سطر أحمر لكل واحدة بيقول معناها:

```
[kiosk][FAIL] no KioskPointerSurface: the fryer cannot be clicked, so the loop cannot be played
```

**لو أي حاجة باينة غلط، انسخ البلوك ده كله و ابعته.** البلوك بيقول اللي ناقص و ليه، فمش محتاج تشرح.

## 8. لو المشهد اتمسح أو مش موجود

من القائمة: **Koshk → Create Demo Scene**. بيعيد بناء المشهد بنفس الأرقام، و بيسجّل سطره في الـConsole.

## 9. حدود معروفة دلوقتي

- **العربي متطبّخ في صورة، مش بخط.** كل كلمة أو جملة في الواجهة متولّدة offline بنفس الـshaper اللي بيترسم بيه الفريمات، و متخزنة في `Assets/Resources/arabic_atlas.png` مع جدول المستطيلات في `Assets/Scripts/Core/ArabicAtlas.cs`. مفيش حزمة تتresolve، و مفيش خط تختاره، و مفيش حاجة تتولد يدوي. لو غيّرت نص في الواجهة، شغّل `python3 Tools/Raster/bake_text.py` تاني و هيعيد بناء الصورة و الجدول.
- **RTLTMPro اختياري مش شرط.** لو حبيت بعدين تستخدم خط حقيقي بدل الصور، ضيف RTLTMPro و اربط TMP font asset فيه عربي. دلوقتي مش محتاجه.
- **المواد لسه من غير تكستشرات:** كل جزء بياخد لونه من الـmaterial، و التكستشرات (الخشب، المعدن، اللوحة) لسه مش مربوطة في الـmaterial بتاع البناء. الصور المرجعية بتاعة الفريمات فيها التكستشرات.

## 10. تحقق سريع

```
python3 Tools/Package/generate.py   # يجدّد المانيفست و نسخة المحرر و كل ملفات .meta
python3 Tools/Package/check.py      # بيفشل لو أي أصل أو فولدر من غير .meta، أو حزمة مش متثبتة،
                                    # أو نسخة المحرر أعلى من المستهدف، أو الـURP مش بيتربط عند الفتح
```

`check.py` بيرجع كود غلط لو فيه أي مشكلة، فممكن يبقى بوابة قبل أي commit.
