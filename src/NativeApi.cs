using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Yurba.Native
{
    // yurba/native/c.h. Programs use App (App.cs); this layer is for what it does not cover.
    public static class NativeApi
    {
        const string Dll = "yurba-native";
        public const int ApiVersion = 1;

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate void Handler(IntPtr call, IntPtr args_json, IntPtr user);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate void TaskCallback(IntPtr user);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate void MessageHandler(int window_id, IntPtr type, IntPtr data_json, IntPtr user);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int yn_api_version();
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr yn_app_create(byte[] options_json);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern void yn_app_destroy(IntPtr app);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int yn_app_primary(IntPtr app);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int yn_app_run(IntPtr app);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern void yn_app_quit(IntPtr app, int code);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern void yn_app_post(IntPtr app, TaskCallback task, IntPtr user);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern void yn_app_emit(IntPtr app, byte[] type, byte[] data_json);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr yn_app_data_dir(IntPtr app);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int yn_window_open(IntPtr app, byte[] options_json);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern void yn_window_close(IntPtr app, int window_id);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern void yn_window_send(IntPtr app, int window_id, byte[] type, byte[] data_json);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern void yn_window_eval(IntPtr app, int window_id, byte[] script);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern void yn_window_load(IntPtr app, int window_id, byte[] url);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr yn_window_hwnd(IntPtr app, int window_id);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern void yn_on_message(IntPtr app, MessageHandler handler, IntPtr user);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern void yn_expose(IntPtr app, byte[] name, Handler handler, IntPtr user);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern int yn_call_window(IntPtr call);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern void yn_call_resolve(IntPtr call, byte[] result_json);
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern void yn_call_reject(IntPtr call, byte[] message);

        // NUL-terminated; null stays null
        public static byte[] Utf8(string s)
        {
            if (s == null) return null;

            byte[] b = new byte[Encoding.UTF8.GetByteCount(s) + 1];
            Encoding.UTF8.GetBytes(s, 0, s.Length, b, 0);

            return b;
        }

        public static string FromUtf8(IntPtr p)
        {
            if (p == IntPtr.Zero) return string.Empty;

            int n = 0;
            while (Marshal.ReadByte(p, n) != 0) n++;

            if (n == 0) return string.Empty;

            byte[] b = new byte[n];
            Marshal.Copy(p, b, 0, n);

            return Encoding.UTF8.GetString(b);
        }
    }
}
