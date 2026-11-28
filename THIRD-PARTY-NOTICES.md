# Third-party notices

VELA-Media is built on open-source software. This file lists the components that are
distributed with the app and the licenses they are used under.

| Component | Used for | License |
|---|---|---|
| VLC media player / libVLC (VideoLAN) | Playback engine | LGPL-2.1-or-later |
| LibVLCSharp | .NET binding for libVLC | LGPL-2.1-or-later |
| TagLibSharp | Audio metadata and album art | LGPL-2.1-or-later |
| CommunityToolkit.Mvvm | MVVM helpers | MIT |
| .NET runtime and WPF | Application platform | MIT |

## LGPL components

libVLC, LibVLCSharp and TagLibSharp are used as unmodified libraries, referenced
through NuGet packages. Because they are dynamically linked, they can be replaced
by compatible builds. License texts are published at:

- LGPL-2.1: https://www.gnu.org/licenses/old-licenses/lgpl-2.1.txt
- VLC source and license information: https://www.videolan.org/vlc/

VLC and VideoLAN are trademarks of the VideoLAN organization. This app is not
affiliated with or endorsed by VideoLAN.

## MIT components

CommunityToolkit.Mvvm and the .NET runtime are distributed under the MIT license:

```
MIT License

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```
