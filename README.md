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

1. Скачайте архив из раздела [Releases]([https://github.com](https://github.com/Aezak7mi/gpu-cache-sweep/releases)
2. Распакуйте его в любую папку и запустите gpu-cache-sweep.exe.
3. Для очистки системных папок (например, в ProgramData) используйте кнопку перезапуска от имени администратора.
Важно: после очистки первый запуск игр может занять больше времени — драйвер и игра заново скомпилируют шейдеры.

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

1. Download the archive from [Releases]([https://github.com](https://github.com/Aezak7mi/gpu-cache-sweep/releases)
2. Extract it to any folder and run gpu-cache-sweep.exe.
3. To clean system folders (such as ProgramData), use the restart as administrator button.
Note: After clearing the cache, the first launch of a game may take longer while the driver and game recompile shaders.
