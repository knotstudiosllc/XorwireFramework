package com.xorwiregames.audio;

import android.content.Context;
import android.media.AudioDeviceCallback;
import android.media.AudioDeviceInfo;
import android.media.AudioManager;

public class MicWatcher {
    public interface Listener { void onDevicesChanged(); }

    private final AudioManager am;
    private final AudioDeviceCallback cb;

    public MicWatcher(Context ctx, final Listener l) {
        am = (AudioManager) ctx.getSystemService(Context.AUDIO_SERVICE);
        cb = new AudioDeviceCallback() {
            @Override public void onAudioDevicesAdded(AudioDeviceInfo[] d) { l.onDevicesChanged(); }
            @Override public void onAudioDevicesRemoved(AudioDeviceInfo[] d) { l.onDevicesChanged(); }
        };
        am.registerAudioDeviceCallback(cb, null);
    }

    public void stop() { am.unregisterAudioDeviceCallback(cb); }
}