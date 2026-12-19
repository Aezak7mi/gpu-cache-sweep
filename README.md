<p align="center">
  <img src="assets/logo.png" width="96" alt="gpu-cache-sweep logo" />
</p>

<h1 align="center">gpu-cache-sweep v0.1.0</h1>

<p align="center">
  Лёгкая утилита для Windows: очистка кэша шейдеров AMD, NVIDIA, Intel, DirectX и Steam с автоподстройкой темы под видеокарту.
</p>

<p align="center">
  <img src="assets/preview1.PNG" alt="gpu-cache-sweep screenshot" />
  <img src="assets/preview2.PNG" alt="gpu-cache-sweep screenshot 2" />
</p>

Лёгкая утилита для Windows: очистка кэша шейдеров AMD, NVIDIA, Intel, DirectX и Steam с автоподстройкой темы под видеокарту.

Возможности

• Автоопределение GPU и темы оформления: палитра окна подстраивается под AMD, NVIDIA, Intel или связку AMD + NVIDIA.
• Три режима работы:
	• Лёгкая очистка — основной кэш DirectX и драйвера.
	• Глубокая очистка — дополнительные кэши (Vulkan, OpenGL, LocalLow, ProgramData) и кэш шейдеров Steam.
	• Режим эксперта — поиск и выборочное удаление нужных папок.
• Фильтр по возрасту файлов: удаление всех файлов или только старше 7, 14, 30 или 90 дней.
• Лог и история очисток, плюс поддержка 4 языков (RU, EN, UK, ZH).

Установка и запуск

1. Скачайте архив из раздела [Releases](https://github.com/Aezak7mi/gpu-cache-sweep/releases).
2. Распакуйте его в любую папку и запустите gpu-cache-sweep.exe.
3. Для очистки системных папок (например, в ProgramData) используйте кнопку перезапуска от имени администратора.
Важно: после очистки первый запуск игр может занять больше времени — драйвер и игра заново скомпилируют шейдеры.

Проверка файла

• SHA-256 (gpu-cache-sweep.exe): 879756D4523CCF27B4BEF1236A1E5526A5B9E278FB0E7027AC970CC54F49D347
• VirusTotal: [VirusTotal](https://www.virustotal.com/gui/file/879756d4523ccf27b4bef1236a1e5526a5b9e278fb0e7027ac970cc54f49d347?nocache=1)
Небольшое число срабатываний у ML-движков связано с тем, что свежий .exe не имеет платной цифровой подписи и работает с реестром и удалением файлов. Исходный код открыт и собирается через Visual Studio (Cash.slnx → конфигурация Release).

!!! Программа находится на стадии активной разработки, пожалуйста, если вы нашли баг или какую либо проблему, сообщите об этом.!!!

English

Lightweight Windows utility for clearing AMD, NVIDIA, Intel, DirectX, and Steam shader caches with a GPU-adaptive color theme.

Features

• Automatic GPU detection and theme: window colors adapt to AMD, NVIDIA, Intel, or dual AMD + NVIDIA setups.
• Three cleanup modes:
	• Light — core DirectX and driver shader caches.
	• Deep — extra caches (Vulkan, OpenGL, LocalLow, ProgramData) and Steam shader caches.
	• Expert — search and selectively delete specific cache folders.
• File age filter: remove all cached files or only files older than 7, 14, 30, or 90 days.
• Cleanup logs and history, plus 4 interface languages (RU, EN, UK, ZH).

Installation & Usage

1. Download the archive from [Releases](https://github.com/Aezak7mi/gpu-cache-sweep/releases).
2. Extract it to any folder and run gpu-cache-sweep.exe.
3. To clean system folders (such as ProgramData), use the restart as administrator button.
Note: After clearing the cache, the first launch of a game may take longer while the driver and game recompile shaders.

File Verification

• SHA-256 (gpu-cache-sweep.exe): 879756D4523CCF27B4BEF1236A1E5526A5B9E278FB0E7027AC970CC54F49D347
• VirusTotal: [VirusTotal](https://www.virustotal.com/gui/file/879756d4523ccf27b4bef1236a1e5526a5b9e278fb0e7027ac970cc54f49d347?nocache=1)
A few ML-based antivirus detections are expected for a new unsigned executable that reads the registry and deletes files. Full source code is available in this repository and builds in Visual Studio (Cash.slnx → Release).

!!! The program is in active development; please report it if you find a bug or any problem.!!!
