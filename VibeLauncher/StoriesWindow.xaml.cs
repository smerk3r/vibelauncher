using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace VibeLauncher;

public partial class StoriesWindow : Window
{
    private sealed record Story(string Category, string Title, string Body);
    private readonly List<Story> _stories =
    [
        new("CS • ИСТОРИЯ", "Последний раунд", "Матч подходил к концу, а команда почти перестала верить в победу. Один игрок предложил не спорить и просто поддержать друг друга. Они собрались, спокойно сыграли вместе и перевернули ход матча. После игры никто не вспоминал счёт — все запомнили команду."),
        new("MINECRAFT • ИСТОРИЯ", "Ночной сервер", "На сервере погасли фонари, и весь город погрузился в темноту. Игроки собрались на площади, чтобы найти причину. За старой библиотекой они обнаружили забытый механизм и записку от первого владельца мира. Так началось их самое большое совместное приключение."),
        new("CS • ИСТОРИЯ", "Новый напарник", "В команду случайно попал игрок, который почти не писал в чат. Он не спорил и всегда поддерживал остальных. После матча ребята узнали, что это была его первая неделя в игре. Они добавили его в друзья — и через месяц он уже сам помогал новичкам."),
        new("MINECRAFT • ИСТОРИЯ", "Секретный вход", "Строитель заметил, что одна картина в замке висит чуть криво. За ней оказался маленький проход в комнату с картой старого мира. На карте была отмечена точка, которой не существовало ни в одном известном биоме. Игроки решили отправиться туда вместе.")
    ];
    private int _index;

    public StoriesWindow()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            Opacity = 0;
            var slide = new TranslateTransform(0, 18);
            StoryPanel.RenderTransform = slide;
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)));
            slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(18, 0, TimeSpan.FromMilliseconds(320)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            ShowStory(0, false);
        };
    }

    private void ShowStory(int index, bool animate)
    {
        _index = (index + _stories.Count) % _stories.Count;
        var story = _stories[_index];
        StoryCategory.Text = story.Category;
        StoryTitle.Text = story.Title;
        StoryBody.Text = story.Body;
        StoryCounter.Text = $"{_index + 1:00} / {_stories.Count:00}";
        StoryProgress.Value = _index + 1;
        if (animate)
        {
            var fade = new DoubleAnimation(0.35, 1, TimeSpan.FromMilliseconds(220));
            StoryPanel.BeginAnimation(OpacityProperty, fade);
        }
    }

    public async void CompleteLogin(string playerName)
    {
        StoryCategory.Text = "ELY.BY • ПОДТВЕРЖДЕНО";
        StoryTitle.Text = "Вы зарегистрировались!";
        StoryBody.Text = $"Аккаунт {playerName} успешно подтверждён. Возвращаем тебя в VibeLauncher...";
        StoryCounter.Text = "✓";
        StoryProgress.Value = _stories.Count;
        await System.Threading.Tasks.Task.Delay(1100);
        BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(260)));
        await System.Threading.Tasks.Task.Delay(280);
        Close();
    }

    private void Previous_Click(object sender, RoutedEventArgs e) => ShowStory(_index - 1, true);
    private void Next_Click(object sender, RoutedEventArgs e) => ShowStory(_index + 1, true);
    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}