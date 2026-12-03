# 🪱 WORMS ZM MR — пошаговая MR-игра для Meta Quest 3

**WORMS ZM MR** — пошаговая тактика в смешанной реальности (mixed reality, MR) для **Meta Quest 3**. Червячки сражаются на арене прямо в комнате. Нарисуй площадку контроллером, запусти бой и посмотри, где окажутся твои бойцы. За ход можно сменить персонажа, перебежать к укрытию, прицелиться и выбрать силу выстрела. За красную команду играет бот.

### 📥 Скачать для Meta Quest 3

[**Скачать RoomBattle-MR.apk**](https://github.com/xelsing1991-maker/Worms-ZM-MR/releases/download/v0.3.2/RoomBattle-MR.apk) · 80 МБ · [Релиз v0.3.2](https://github.com/xelsing1991-maker/Worms-ZM-MR/releases/tag/v0.3.2)

Аккаунт GitHub для скачивания не нужен. На странице релиза файл лежит в разделе **Assets**.

![Синие и красные червячки на травяной арене, кадр с Meta Quest 3](docs/screenshots/quest-arena.jpg)

## 🥽 Установка

1. Включи режим разработчика на Quest 3, подключи шлем по USB и подтверди запрос на отладку.
2. Скачай APK и выполни в папке с файлом:

   ```powershell
   adb install -r RoomBattle-MR.apk
   ```

3. В библиотеке шлема открой **Неизвестные источники → Room Battle MR**.

## 🎮 Первый бой

1. В меню **Площадки** выбери ручную разметку. Правый триггер ставит точки. Кнопка **X** переключает прямоугольник и контур, а **A** завершает разметку.
2. В **Генерации арены** можно заново разместить объекты или перемешать позиции бойцов. Затем выбери **Начать бой**.
3. Ходи левым стиком относительно взгляда, прыгай кнопкой **A**, целься правым стиком. Для оружия с зарядом удерживай правый триггер и отпускай, когда набрал нужную силу.
4. Чтобы сменить оружие, наведи контроллер на **Оружие** и нажми триггер. Кнопка **Menu** открывает паузу и возвращает в бой.

Ручная площадка покрывается травой. Взрывы могут разбить укрытия и оставляют следы на земле. Ручной режим работает без доступа к сохранённой комнате. Загрузка системного скана зависит от того, разрешит ли Quest приложению читать данные сцены.

![Червячки рядом со следом взрыва, кадр с Meta Quest 3](docs/screenshots/quest-blast.jpg)

Оба кадра взяты из записи игры на Quest 3.

## 🤖 Как играет бот

Игровой ИИ оценивает варианты выстрела и выбирает оружие, направление, угол и скорость снаряда. На результат влияют препятствия и ветер. Ручная разметка позволяет устроить бой на выбранной поверхности, даже если Quest не даёт прочитать сохранённый скан комнаты.

**English:** WORMS ZM MR is a turn-based mixed reality tactics game for Meta Quest 3. Draw an arena in your room, move between cover and take turns against an AI opponent. The Unity project and Android APK are available on GitHub.

`#MetaQuest3` `#MixedReality` `#TurnBasedTactics` `#GameAI` `#UnityXR`

## 🛠️ Сборка из исходников

Открой проект в Unity **6000.0.59f2** с модулем Android Build Support. Входная сцена находится в `Assets/RoomBattle/Scenes/RoomBattle.unity`. Для командной сборки из корня проекта в PowerShell:

```powershell
& 'C:\Program Files\Unity\Hub\Editor\6000.0.59f2\Editor\Unity.exe' -batchmode -quit -projectPath "$PWD" -executeMethod RoomBattleBuild.BuildAndroid -logFile build.log
```

Готовый APK появится в `Builds/RoomBattle-MR.apk`.

Проект использует компоненты Project Phanto от Meta. Условия исходного проекта и сторонних компонентов описаны в [LICENSE.txt](LICENSE.txt) и [THIRD_PARTY_NOTICES.txt](THIRD_PARTY_NOTICES.txt).
