using UnityEngine;

public interface ITankinput
{
    //关于移动方法
    float Throttle { get; }  //获取移动
    float Steer { get; }  //获取左右

    //转向方法
    Vector2 LookInput { get; }  //瞄准方向



    //关于开火方法
    bool FirePressed { get; }    //按住开火键
    bool FireTriggered { get; }  //按下开火键，单发使用

     
    //显示鼠标
    bool isVisualable { get; }


}

