// Bridge between Unity and the YouTube Playables SDK (ytgame, loaded by the WebGL template before any game code).
// Based on Google's YTGameWrapper sample (Apache 2.0). Differences: results come back through C# function pointers
// (no GameObject name or global unity instance needed), loadData and saveData report failures, rewarded ads tell
// "declined" apart from "no ad available", and pause also stops Unity's main loop and Web Audio.
var YTGameSDKLib = {
  $YTG: {
    has: function () { return typeof ytgame !== 'undefined'; },
    str: function (s) {   // JS string -> malloc'd UTF-8, caller frees
      s = (s === undefined || s === null) ? '' : String(s);
      var n = lengthBytesUTF8(s) + 1, p = _malloc(n);
      stringToUTF8(s, p, n);
      return p;
    },
    paused: false,
    setPaused: function (p) {
      if (YTG.paused === p) return;
      YTG.paused = p;
      try {
        var ctx = (typeof WEBAudio !== 'undefined') ? WEBAudio.audioContext : null;
        if (ctx) {
          if (p) {
            // Unity resumes its audio on every tap (browser autoplay unlock). While YouTube has the game paused,
            // nothing may play, so hold resume() off until onResume.
            ctx.resume = function () { return Promise.resolve(); };
            ctx.suspend();
          } else {
            delete ctx.resume;   // back to AudioContext.prototype.resume
            ctx.resume();
          }
        }
      } catch (e) {}
      try { if (p) Browser.mainLoop.pause(); else Browser.mainLoop.resume(); } catch (e) {}
    }
  },

  YT_InPlayablesEnv: function () {
    return (typeof ytgame !== 'undefined' && ytgame.IN_PLAYABLES_ENV) ? 1 : 0;
  },
  YT_InPlayablesEnv__deps: ['$YTG'],

  YT_SdkVersion: function () {
    return YTG.str(YTG.has() ? ytgame.SDK_VERSION : '');
  },
  YT_SdkVersion__deps: ['$YTG'],

  YT_FirstFrameReady: function () {
    if (YTG.has()) try { ytgame.game.firstFrameReady(); } catch (e) { console.warn('[YT] firstFrameReady', e); }
  },
  YT_FirstFrameReady__deps: ['$YTG'],

  YT_GameReady: function () {
    if (YTG.has()) try { ytgame.game.gameReady(); } catch (e) { console.warn('[YT] gameReady', e); }
  },
  YT_GameReady__deps: ['$YTG'],

  // cb(ok, dataPtr)
  YT_LoadData: function (cb) {
    function done(ok, s) { var p = YTG.str(s); {{{ makeDynCall('vii', 'cb') }}}(ok, p); _free(p); }
    if (!YTG.has()) { done(0, ''); return; }
    try {
      ytgame.game.loadData().then(function (d) { done(1, d); }, function (e) { console.warn('[YT] loadData failed', e); done(0, ''); });
    } catch (e) { console.warn('[YT] loadData', e); done(0, ''); }
  },
  YT_LoadData__deps: ['$YTG'],

  // cb(requestId, ok)
  YT_SaveData: function (dataPtr, requestId, cb) {
    var s = UTF8ToString(dataPtr);
    function done(ok) { {{{ makeDynCall('vii', 'cb') }}}(requestId, ok); }
    if (!YTG.has()) { done(0); return; }
    try {
      ytgame.game.saveData(s).then(function () { done(1); }, function (e) { console.warn('[YT] saveData failed', e); done(0); });
    } catch (e) { console.warn('[YT] saveData', e); done(0); }
  },
  YT_SaveData__deps: ['$YTG'],

  YT_SendScore: function (score) {
    if (YTG.has()) try { ytgame.engagement.sendScore({ value: score | 0 }).catch(function (e) { console.warn('[YT] sendScore', e); }); } catch (e) {}
  },
  YT_SendScore__deps: ['$YTG'],

  YT_IsAudioEnabled: function () {
    if (!YTG.has()) return 1;
    try { return ytgame.system.isAudioEnabled() ? 1 : 0; } catch (e) { return 1; }
  },
  YT_IsAudioEnabled__deps: ['$YTG'],

  // audioCb(enabled), pauseCb(), resumeCb()
  YT_RegisterCallbacks: function (audioCb, pauseCb, resumeCb) {
    if (!YTG.has()) return;
    try {
      ytgame.system.onAudioEnabledChange(function (on) { {{{ makeDynCall('vi', 'audioCb') }}}(on ? 1 : 0); });
      ytgame.system.onPause(function () {
        {{{ makeDynCall('v', 'pauseCb') }}}();   // C# saves and stops gameplay first...
        YTG.setPaused(true);                      // ...then the main loop and Web Audio stop
      });
      ytgame.system.onResume(function () {
        YTG.setPaused(false);
        {{{ makeDynCall('v', 'resumeCb') }}}();
      });
    } catch (e) { console.warn('[YT] register callbacks', e); }
  },
  YT_RegisterCallbacks__deps: ['$YTG', '$Browser'],

  YT_RequestInterstitial: function () {
    if (YTG.has()) try { ytgame.ads.requestInterstitialAd().catch(function () {}); } catch (e) {}
  },
  YT_RequestInterstitial__deps: ['$YTG'],

  // cb(requestId, result): 1 = reward earned, 0 = no reward (closed early), -1 = no ad could be shown
  YT_RequestRewarded: function (idPtr, requestId, cb) {
    var id = UTF8ToString(idPtr);
    function done(r) { {{{ makeDynCall('vii', 'cb') }}}(requestId, r); }
    if (!YTG.has()) { done(-1); return; }
    try {
      ytgame.ads.requestRewardedAd(id).then(function (earned) { done(earned ? 1 : 0); }, function (e) { console.warn('[YT] rewarded ad unavailable', e); done(-1); });
    } catch (e) { done(-1); }
  },
  YT_RequestRewarded__deps: ['$YTG'],

  // Replaces Emscripten's emscripten_set_interval. Unity uses it as a backup ticker that steps frames whenever the
  // normal requestAnimationFrame loop is not running (meant for background tabs). While YouTube has the game paused
  // that would keep rendering and running game code, so the tick is skipped until onResume.
  emscripten_set_interval: function (cb, msecs, userData) {
    return setInterval(function () {
      if (YTG.paused) return;
      callUserCallback(function () { {{{ makeDynCall('vi', 'cb') }}}(userData); });
    }, msecs);
  },
  emscripten_set_interval__deps: ['$YTG', '$callUserCallback'],

  YT_LogError: function () { if (YTG.has()) try { ytgame.health.logError(); } catch (e) {} },
  YT_LogError__deps: ['$YTG'],
  YT_LogWarning: function () { if (YTG.has()) try { ytgame.health.logWarning(); } catch (e) {} },
  YT_LogWarning__deps: ['$YTG'],
};

autoAddDeps(YTGameSDKLib, '$YTG');
mergeInto(LibraryManager.library, YTGameSDKLib);
