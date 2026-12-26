using System;
using System.Collections.Generic;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Xml.Linq;

namespace HelloArc
{
    /// <summary>演示单继承与 VTable 虚方法分发的动物基类。</summary>
    public class Animal
    {
        public string Name;

        public Animal(string name)
        {
            Name = name;
        }

        public virtual string Speak()
        {
            return Name + ": ...";
        }
    }

    public class Dog : Animal
    {
        public Dog(string name) : base(name) { }

        public override string Speak()
        {
            return Name + ": Woof!";
        }
    }

    public class Cat : Animal
    {
        public Cat(string name) : base(name) { }

        public override string Speak()
        {
            return Name + ": Meow!";
        }
    }

    /// <summary>演示 ARC 字符串、泛型 List&lt;T&gt;、虚方法多态、控制台输入与零泄漏回收的示例入口。</summary>
    public static class Program
    {
        private static void RunM4Demo()
        {
            // 1. ARC String concat & equality
            string greeting = "Hello, " + "ILLVM ARC!";
            Console.WriteLine(greeting);
            Console.Write("Length = ");
            Console.WriteLine(greeting.Length);
            Console.Write("Equals check = ");
            Console.WriteLine(greeting == "Hello, ILLVM ARC!");

            // 2. Value-type List<int> (generic monomorphization + array resize)
            List<int> nums = new List<int>();
            for (int i = 1; i <= 10; i++)
            {
                nums.Add(i * i);
            }
            int sum = 0;
            for (int i = 0; i < nums.Count; i++)
            {
                sum += nums[i];
            }
            Console.Write("List<int> sum of 1^2..10^2 = ");
            Console.WriteLine(sum);

            // 3. Polymorphic List<Animal> (VTable virtual dispatch + nested ARC cleanup)
            List<Animal> zoo = new List<Animal>();
            zoo.Add(new Dog("Rex"));
            zoo.Add(new Cat("Mimi"));
            zoo.Add(new Dog("Buddy"));

            for (int i = 0; i < zoo.Count; i++)
            {
                string sound = zoo[i].Speak();
                Console.WriteLine(sound);
            }

            Console.Write("Live objects inside scope = ");
            Console.WriteLine(Arc.LiveObjectCount());

            // 4. Console.ReadLine() via pure Win32 ReadFile
            string input = Console.ReadLine();
            if (input.Length > 0)
            {
                Console.WriteLine("Echo: " + input);
            }
        }
        private const uint MB_OKCANCEL = 0x00000001;
        private const uint MB_ICONINFORMATION = 0x00000040;
        private const int IDOK = 1;

        [DllImport("user32.dll", ExactSpelling = true)]
        public static extern unsafe int MessageBoxW(
            IntPtr hWnd,
            char* lpText,
            char* lpCaption,
            uint uType);

        public static unsafe int Main()
        {
            string text = "这是通过 unsafe 指针传入的内容。";
            string caption = text.Length.ToString();

            int result;
            fixed (char* pText = text)
            fixed (char* pCaption = caption)
            {
                result = MessageBoxW(
                    IntPtr.Zero,
                    pText,
                    pCaption,
                    MB_OKCANCEL | MB_ICONINFORMATION);
            }

            Console.WriteLine(result == IDOK ? "用户点击了确定" : "用户取消了操作");

            int a = 0;
            Console.WriteLine($"123{a}123");
            Console.WriteLine("=== ILLVM Native AOT (M4: String + Array + VTable + Generics) ===");
            RunM4Demo();
            Console.Write("After RunM4Demo exit, live objects = ");
            Console.WriteLine(Arc.LiveObjectCount());

            return Arc.LiveObjectCount() == 0 ? 0 : 1;
        }
    }
}
