#nullable enable

using System;
using System.Linq;
using Godot;

namespace MagicznyMiecz;

internal sealed partial class ControlsOptions : ScrollContainer
{
    private readonly MatchPreferences _settings = new();
    private MatchInput.Binding? _capturing;
    private VBoxContainer _rows = null!;
    private Label _status = null!;
    private Button? _bindingButton;
    private bool _ignoreRelease;

    public override void _Ready()
    {
        _rows = GetNode<VBoxContainer>("Rows");
        Populate();
        VisibilityChanged += () =>
        {
            if (!IsVisibleInTree())
                _capturing = null;
        };
    }

    private void Populate()
    {
        MatchControls.Clear(_rows);
        _status = MatchControls.Text(_rows, "");
        Slider("Czułość przeciągania", "drag_scale", 1);
        Slider("Czułość przybliżania", "zoom_scale", 1);
        Slider("Prędkość przesuwania klawiaturą", "key_pan_scale", 1);
        Toggle("Automatyczne podążanie", "auto_follow", true);
        Toggle("Przesuwanie przy krawędzi planszy", "edge_pan", false);
        MatchControls.Button(_rows, "Przywróć sterowanie domyślne", () =>
        {
            MatchInput.Reset(_settings);
            _settings.Save("drag_scale", 1d);
            _settings.Save("zoom_scale", 1d);
            _settings.Save("key_pan_scale", 1d);
            _settings.Save("auto_follow", true);
            _settings.Save("edge_pan", false);
            Populate();
        });
        foreach (var binding in MatchInput.All)
        {
            Button button = null!;
            button = MatchControls.Button(_rows, Title(binding), () =>
            {
                if (_capturing is { } previous && _bindingButton is { } current)
                    current.Text = Title(previous);
                _capturing = binding;
                _bindingButton = button;
                button.Text = $"{binding.Caption} · naciśnij klawisz lub przycisk myszy";
                _status.Text = "";
            });
        }
    }

    public override void _Input(InputEvent input)
    {
        if (_ignoreRelease && (input is InputEventKey { Pressed: false } || input is InputEventMouseButton { Pressed: false }))
        {
            _ignoreRelease = false;
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_capturing is not { } binding || !IsVisibleInTree() || input is not (InputEventMouseButton { Pressed: true } or InputEventKey { Pressed: true, Echo: false }))
            return;
        GetViewport().SetInputAsHandled();
        _ignoreRelease = input is not InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown };
        var error = input is InputEventKey { AltPressed: true } or InputEventKey { CtrlPressed: true } or
            InputEventKey { MetaPressed: true }
            ? "Wybierz pojedynczy klawisz."
            : MatchInput.Assign(_settings, binding, input);
        _status.Text = error ?? "Zapisano przypisanie.";
        if (error is not null)
            return;
        _capturing = null;
        if (_bindingButton is { } button)
            button.Text = Title(binding);
    }

    private string Title(MatchInput.Binding binding) =>
        binding.Caption + " · " + string.Join(" / ", MatchInput.Read(_settings, binding).Select(input => input.AsText()));

    private void Slider(string label, string key, double fallback)
    {
        MatchControls.Text(_rows, label);
        var slider = new HSlider { MinValue = 0.25, MaxValue = 3, Step = 0.05, Value = _settings.Read(key, fallback).AsDouble() };
        _rows.AddChild(slider);
        slider.ValueChanged += value => _settings.Save(key, value);
    }

    private void Toggle(string label, string key, bool fallback)
    {
        var toggle = new CheckButton { Text = label, ButtonPressed = _settings.Read(key, fallback).AsBool() };
        _rows.AddChild(toggle);
        toggle.Toggled += value => _settings.Save(key, value);
    }
}
