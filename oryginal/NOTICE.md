# Notice and attribution

**VoiceInk for Windows** is an independent, unofficial port. It is **not affiliated with, sponsored by or endorsed by** the
author of the original macOS application.

## Original work

- [VoiceInk](https://github.com/Beingpax/VoiceInk) by Prakash Joshi Pax, licensed under the GNU General Public License v3.0.
- This port is a from-scratch C#/.NET re-implementation of the application's behavior. Prompt templates, the feature set,
  data-model ideas and several algorithms (e.g. phonetic vocabulary matching, word-replacement variants, smart punctuation,
  trigger-word detection, mode templates) are ported from the original Swift sources and are therefore distributed under the
  same GPL-3.0 license. The full license text is in [LICENSE](LICENSE).
- "VoiceInk" is the name of the original author's product. If you redistribute this port, please make clear that it is an
  unofficial Windows port and consider using a distinct name for your own fork.

## Third-party components

| Component | Use | License |
|---|---|---|
| [Whisper.net](https://github.com/sandrohanea/whisper.net) (+ Runtime, Vulkan runtime) | .NET bindings for whisper.cpp | MIT |
| [whisper.cpp](https://github.com/ggml-org/whisper.cpp) | speech recognition engine (via Whisper.net) | MIT |
| [NAudio](https://github.com/naudio/NAudio) | audio capture, playback, decoding | MIT |
| [xUnit](https://xunit.net/) | unit tests only | Apache-2.0 |

## Models

Speech models are **not** part of this repository. They are downloaded on demand from the
[ggerganov/whisper.cpp](https://huggingface.co/ggerganov/whisper.cpp) repository on Hugging Face; OpenAI Whisper weights are MIT
licensed. Cloud providers and AI APIs are used only when you configure them with your own keys, subject to their terms.
