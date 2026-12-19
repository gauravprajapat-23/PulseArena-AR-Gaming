# Android AR candidate inventory

AR-P00-02 · Catalogue review on 19 December 2026

All three model names appear in Google's [ARCore device list](https://developers.google.com/ar/devices). Google lists Depth API support for all three. Depth is optional for the first surface-placement test. The OS column is the documented baseline for the model, never a reading from the user's phone. The relative tiers define a sampling plan and carry no measured performance claim.

| Candidate | Documented Android baseline | ARCore | Planned test tier | Physical run |
| --- | --- | --- | --- | --- |
| Motorola moto g54 5G | [Android 13](https://www.motorola.in/smartphones-moto-g54-5g/p?skuId=366) | Listed, Depth API | Lower cost, minimum effects | Pending |
| Samsung Galaxy A54 5G | [Android 13](https://news.samsung.com/global/the-samsung-galaxy-a54-5g-and-galaxy-a34-5g-awesome-experiences-for-all) | Listed, Depth API | Mid-range, 30 FPS reference | Pending |
| Google Pixel 8 Pro | [Android 14](https://support.google.com/product-documentation/answer/13662136?hl=en-IN) | Listed, Depth API | High-end, thermal comparison | Pending |

## On-device preflight

Use an available certified model. Substitutions should record the exact variant, installed OS and model-list match. A certified model alone does not guarantee that an AR session is ready. Test the real software version and permission state. Keep serial numbers, account details and room images out of shared evidence.

~~~powershell
adb shell getprop ro.product.manufacturer
adb shell getprop ro.product.model
adb shell getprop ro.build.version.release
adb shell getprop ro.build.version.sdk
adb shell getprop ro.product.cpu.abilist
adb shell pm path com.google.ar.core
adb shell dumpsys package com.google.ar.core | Select-String 'versionName='
~~~

1. Record the OS, CPU ABI, exact model, AR service and installed app/browser versions. Use the device's current supported OS. Never downgrade to match a baseline.
2. Verify AR availability at runtime, prompt for an AR service update where supported, and handle denied camera access. If unavailable, explain the issue and allow exit. A non-AR session cannot count as a pass.
3. Start on a flat, textured surface in a well-lit private area. Compare a low-texture surface, tracking interruption, permission refusal and resume. Stop if conditions become unsafe.
4. Capture the tests in the [gate record](qa/RECORD.md). The G1 native run needs one physical ARCore phone. G3 needs two to four phones together. Three distinct models and a fourth handset for four-player tests are required for the G5 matrix.

See [Google's AR installation and availability flow](https://developers.google.com/ar/develop/unity-arf/enable-arcore) and [WebXR setup requirements](https://developers.google.com/ar/develop/webxr/requirements).
