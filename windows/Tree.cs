using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public class Tree {
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 public struct Entry{
  public int size,usage,id;public IntPtr heap;public int module,threads,parent,priority,flags;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string name;
 }
 [DllImport("kernel32.dll")]static extern IntPtr CreateToolhelp32Snapshot(int flags,int pid);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool Process32First(IntPtr h,ref Entry e);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool Process32Next(IntPtr h,ref Entry e);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr h);
 public static Dictionary<int,Entry> Snapshot(){
  var map=new Dictionary<int,Entry>();IntPtr h=CreateToolhelp32Snapshot(2,0);
  if(h==new IntPtr(-1))return map;
  try{Entry e=new Entry();e.size=Marshal.SizeOf(e);if(Process32First(h,ref e))do{map[e.id]=e;}while(Process32Next(h,ref e));}finally{CloseHandle(h);}
  return map;
 }
}
