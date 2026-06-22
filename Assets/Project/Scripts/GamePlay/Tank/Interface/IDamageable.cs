using UnityEngine;

public interface IDamageable
{
    float Health { get; } //接受当前生命值
    float MaxHealth { get; } //接受最大生命值
    
    bool Alive { get; } //接受是否活着
    

    
    void TakeDamage(float damage,int attackerConnectionID); //接受攻击者的id及伤害


}
