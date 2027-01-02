# Connect Claude Code to Unity and Blender

MCP lets Claude Code work inside the open Unity Editor and Blender: run tests, read errors, take pictures, make models.
These are the steps for Windows, as set up on this project on 2 January 2027.

| | Unity | Blender |
|---|---|---|
| Tool | [MCP for Unity](https://github.com/CoplayDev/unity-mcp) 10.4.1 | [MCP for Blender](https://github.com/ahujasid/mcp-for-blender) 2.7.1, add-on 2.12 |
| Tested with | Unity 6000.7.1f1 | Blender 5.3.1 |
| Claude talks to | `http://127.0.0.1:8080/mcp` | `uvx mcp-for-blender`, which finds Blender on port 9876 |
| Name in Claude | `UnityMCP` | `blender` |

Both are made by other people, not by Unity or Blender. Use only the links above.

## 1. First, once on each PC

Install [Claude Code](https://claude.com/claude-code), Git, and **uv** (it runs both servers). In PowerShell:

```powershell
winget install --id=astral-sh.uv -e
```

Close the terminal, open a new one and check:

```powershell
uv --version
git --version
claude --version
```

## 2. Unity

**This project already has the package** in `Packages/manifest.json`, so start at step 2. In a new project, start at step 1.

1. In Unity open **Window > Package Manager**, press **+**, choose **Install package from git URL** and paste:
   ```
   https://github.com/CoplayDev/unity-mcp.git?path=/MCPForUnity#main
   ```
2. Open **Window > MCP for Unity > Toggle MCP Window** (Ctrl+Shift+M).
3. Choose the **HTTP Local** transport with the URL `http://127.0.0.1:8080`, and press **Start Server**. Leave the black server window open.
4. If the window says there is no session, press **Start Session**.
5. In a terminal **in the project folder**, tell Claude Code about it:
   ```powershell
   claude mcp add --transport http UnityMCP http://127.0.0.1:8080/mcp
   ```
   The window can also do this: under **Client Configuration** choose Claude Code and press **Configure**.

## 3. Blender

1. Install the add-on. In a terminal:
   ```powershell
   uvx mcp-for-blender install-addon
   ```
2. In Blender open **Edit > Preferences > Add-ons** and turn on **MCP for Blender**.
3. In the 3D view press **N** and open the **MCP for Blender** tab. If it says "Not connected", press **Connect to MCP server**.
4. In a terminal **in the project folder**:
   ```powershell
   claude mcp add blender -- uvx mcp-for-blender
   ```

Save all Blender work in `D:\Project\Graphics\Assets\lakpura`, not in the Unity project.

## 4. Check

Open Unity and Blender, and start Claude Code again in the project folder. Then:

```powershell
claude mcp list
```

`UnityMCP` and `blender` should both be connected. Inside Claude Code, `/mcp` shows the same and can reconnect. Then ask:

- "Read the Unity console."
- "What is in my Blender scene?"

## Every day

1. Open Unity, and see that the server and session run in the MCP window.
2. Open Blender, if models are needed.
3. Start `claude` in the project folder.

## When it doesn't work

| Problem | What to do |
|---|---|
| Unity: `ECONNREFUSED` | The server isn't running. Open the MCP window, press **Start Server**, then `/mcp` in Claude Code |
| Unity stops answering for some seconds | Normal while it compiles or builds. Wait and try again |
| Port 8080 is used by another program | Change the port in the MCP window, then run `claude mcp remove UnityMCP` and add it again with the new port |
| Two Unity projects are open | Tell Claude which project to use |
| `uvx` is not found | Open a new terminal. If it still fails, install uv again |
| Blender is not found | Open Blender and press **Connect to MCP server** in the **N** panel |
| Blender says the add-on is old | Run `uvx mcp-for-blender install-addon` again and restart Blender |
| The tools are missing in Claude | Start Claude Code in the **project folder**: the two are added for this folder only |

## Safety

- Both can run code on this PC with your rights. Save and commit your work before big changes.
- Keep the addresses on this PC (`127.0.0.1` and `localhost`). Don't open them to the network.
- Don't write API keys in this file or any file that goes into Git.

## Take it away

```powershell
claude mcp remove UnityMCP
claude mcp remove blender
```
