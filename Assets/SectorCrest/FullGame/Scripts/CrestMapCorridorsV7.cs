using System.Collections.Generic;
using UnityEngine;

namespace SectorCrest.FullGame
{
    // Fixed authored, clearance-checked V7 layout. Nothing is randomly placed on the clients.
    // Two entries per map: hall (0m), cellar (-6m). Yard remains the open arena.
    public static partial class CrestMap
    {
        static readonly Vector4[][] corridorWallsV7={
            new Vector4[]{
                new Vector4(-73.5f,-60.5f,-49f,-60.5f),new Vector4(-41f,-60.5f,-16.5f,-60.5f),new Vector4(-9.5f,-60.5f,9.5f,-60.5f),new Vector4(16.5f,-60.5f,30.5f,-60.5f),new Vector4(59.5f,-60.5f,73.5f,-60.5f),
                new Vector4(79.5f,-60.5f,90.5f,-60.5f),new Vector4(-57f,-33.5f,-37f,-33.5f),new Vector4(-29f,-33.5f,-8.5f,-33.5f),new Vector4(34.5f,-33.5f,52f,-33.5f),new Vector4(60f,-33.5f,77f,-33.5f),
                new Vector4(8.5f,-33.5f,23.5f,-33.5f),new Vector4(67f,-14f,96f,-14f),new Vector4(34f,-14f,61f,-14f),new Vector4(-37f,-14f,-15.5f,-14f),new Vector4(-67.5f,-14f,-47f,-14f),
                new Vector4(13f,-14f,24f,-14f),new Vector4(-89f,13f,-62.5f,13f),new Vector4(-53.5f,13f,-27.5f,13f),new Vector4(-19.5f,13f,6f,13f),new Vector4(14f,13f,40f,13f),
                new Vector4(52f,13f,73.5f,13f),new Vector4(8f,40f,28.5f,40f),new Vector4(36.5f,40f,57f,40f),new Vector4(-96f,40f,-76.5f,40f),new Vector4(-68.5f,40f,-49f,40f),
                new Vector4(-43f,40f,-29.5f,40f),new Vector4(-21.5f,40f,-8f,40f),new Vector4(87f,40f,96f,40f),new Vector4(-48.5f,59f,-26f,59f),new Vector4(-18f,59f,5f,59f),
                new Vector4(13f,59f,35.5f,59f),new Vector4(43.5f,59f,66f,59f),new Vector4(78f,59f,96f,59f),new Vector4(-96f,59f,-83f,59f),new Vector4(-75f,59f,-61.5f,59f),
                new Vector4(-76f,-48.5f,-76f,-25.5f),new Vector4(-76f,-6.5f,-76f,11.5f),new Vector4(-76f,20.5f,-76f,34.5f),new Vector4(-76f,54f,-76f,68f),new Vector4(-76f,-64.5f,-76f,-51.5f),
                new Vector4(-76f,-22.5f,-76f,-9.5f),new Vector4(-49f,-12.5f,-49f,11.5f),new Vector4(-49f,14.5f,-49f,38.5f),new Vector4(-49f,-59f,-49f,-38.5f),new Vector4(-49f,41.5f,-49f,53f),
                new Vector4(-49f,-32f,-49f,-21f),new Vector4(-25f,-59f,-25f,-35f),new Vector4(-25f,11.5f,-25f,27.5f),new Vector4(-25f,56f,-25f,68f),new Vector4(-8f,-9.5f,-8f,11.5f),
                new Vector4(-8f,14.5f,-8f,31.5f),new Vector4(-8f,41.5f,-8f,57.5f),new Vector4(15f,-12.5f,15f,11.5f),new Vector4(15f,-32f,15f,-15.5f),new Vector4(15f,41.5f,15f,57.5f),
                new Vector4(15f,24.5f,15f,38.5f),new Vector4(40.5f,41.5f,40.5f,61f),new Vector4(40.5f,20.5f,40.5f,38.5f),new Vector4(40.5f,-55f,40.5f,-45.5f),new Vector4(63f,-59f,63f,-42f),
                new Vector4(63f,14.5f,63f,29.5f),new Vector4(63f,-32f,63f,-22.5f),new Vector4(89.5f,41.5f,89.5f,57.5f),new Vector4(89.5f,11.5f,89.5f,24.5f)
            },
            new Vector4[]{
                new Vector4(28f,-43f,52f,-43f),new Vector4(-57f,-43f,-40.5f,-43f),new Vector4(-32.5f,-43f,-19f,-43f),new Vector4(-11f,-43f,3f,-43f),new Vector4(64f,-43f,76f,-43f),
                new Vector4(-76f,-22f,-49f,-22f),new Vector4(23.5f,-22f,42f,-22f),new Vector4(-41f,-22f,-27f,-22f),new Vector4(-1f,-22f,12.5f,-22f),new Vector4(63f,-22f,76f,-22f),
                new Vector4(-19f,-22f,-9f,-22f),new Vector4(-63f,8f,-40f,8f),new Vector4(-11f,8f,7f,8f),new Vector4(15f,8f,33.5f,8f),new Vector4(41.5f,8f,59.5f,8f),
                new Vector4(-66.5f,30.5f,-39f,30.5f),new Vector4(-8f,30.5f,19f,30.5f),new Vector4(-33f,30.5f,-14f,30.5f),new Vector4(8f,49.5f,33.5f,49.5f),new Vector4(-30.5f,49.5f,-8f,49.5f),
                new Vector4(42.5f,49.5f,57f,49.5f),new Vector4(-76f,49.5f,-64f,49.5f),new Vector4(-56f,49.5f,-43.5f,49.5f),new Vector4(-57f,32f,-57f,54f),new Vector4(-57f,-20.5f,-57f,1f),
                new Vector4(-57f,9.5f,-57f,29f),new Vector4(-57f,-41.5f,-57f,-23.5f),new Vector4(-57f,-54f,-57f,-44.5f),new Vector4(-35f,11.5f,-35f,21.5f),new Vector4(-9f,-20.5f,-9f,-1.5f),
                new Vector4(-9f,9.5f,-9f,25f),new Vector4(-9f,-37f,-9f,-23.5f),new Vector4(-9f,-54f,-9f,-44.5f),new Vector4(-9f,39f,-9f,48f),new Vector4(17.5f,9.5f,17.5f,29f),
                new Vector4(17.5f,32f,17.5f,48f),new Vector4(37f,-41.5f,37f,-23.5f),new Vector4(37f,33.5f,37f,47f),new Vector4(68f,-20.5f,68f,5.5f),new Vector4(68f,11.5f,68f,30f),
                new Vector4(68f,-54f,68f,-44.5f)
            },
            new Vector4[]{
                new Vector4(-71.5f,-59.5f,-42f,-59.5f),new Vector4(29f,-59.5f,52.5f,-59.5f),new Vector4(60.5f,-59.5f,84f,-59.5f),new Vector4(-89.5f,-59.5f,-74.5f,-59.5f),new Vector4(-28f,-59.5f,-15.5f,-59.5f),
                new Vector4(-7.5f,-59.5f,5f,-59.5f),new Vector4(-74f,-37f,-45f,-37f),new Vector4(-37f,-37f,-8f,-37f),new Vector4(8f,-37f,28f,-37f),new Vector4(36f,-37f,56f,-37f),
                new Vector4(-13.5f,-9.5f,13.5f,-9.5f),new Vector4(-45f,-9.5f,-28.5f,-9.5f),new Vector4(-94f,-9.5f,-79.5f,-9.5f),new Vector4(-71.5f,-9.5f,-57f,-9.5f),new Vector4(58f,-9.5f,71.5f,-9.5f),
                new Vector4(-73.5f,11.5f,-44f,11.5f),new Vector4(67.5f,11.5f,94f,11.5f),new Vector4(-12.5f,11.5f,12.5f,11.5f),new Vector4(44f,11.5f,59.5f,11.5f),new Vector4(64f,37f,94f,37f),
                new Vector4(-36f,37f,-11f,37f),new Vector4(-94f,37f,-72f,37f),new Vector4(9f,37f,28.5f,37f),new Vector4(36.5f,37f,56f,37f),new Vector4(-47.5f,64f,-24.5f,64f),
                new Vector4(-21.5f,64f,1.5f,64f),new Vector4(9.5f,64f,32f,64f),new Vector4(40f,64f,63f,64f),new Vector4(71f,64f,94f,64f),new Vector4(-94f,64f,-76f,64f),
                new Vector4(-68f,64f,-50.5f,64f),new Vector4(-72f,-35.5f,-72f,-11f),new Vector4(-72f,13f,-72f,35.5f),new Vector4(-72f,-58f,-72f,-38.5f),new Vector4(-72f,-8f,-72f,10f),
                new Vector4(-72f,38.5f,-72f,51f),new Vector4(-72f,59f,-72f,71f),new Vector4(-72f,-71f,-72f,-61f),new Vector4(-52.5f,13f,-52.5f,34f),new Vector4(-52.5f,42f,-52.5f,62.5f),
                new Vector4(-52.5f,-58f,-52.5f,-46.5f),new Vector4(-52.5f,-71f,-52.5f,-61f),new Vector4(-30f,-35.5f,-30f,-11f),new Vector4(-30f,-8f,-30f,6f),new Vector4(-30f,14f,-30f,27.5f),
                new Vector4(-30f,38.5f,-30f,49.5f),new Vector4(-30f,-58.5f,-30f,-49.5f),new Vector4(-6f,13f,-6f,34f),new Vector4(-6f,52.5f,-6f,62.5f),new Vector4(23f,38.5f,23f,62.5f),
                new Vector4(23f,-57f,23f,-38.5f),new Vector4(23f,-35.5f,23f,-18.5f),new Vector4(23f,24.5f,23f,35.5f),new Vector4(44f,13f,44f,35.5f),new Vector4(44f,-35.5f,44f,-17f),
                new Vector4(44f,-9f,44f,10f),new Vector4(44f,47f,44f,62.5f),new Vector4(71f,38.5f,71f,62.5f),new Vector4(71f,13f,71f,35.5f),new Vector4(71f,-29f,71f,-11f),
                new Vector4(71f,-8f,71f,10f),new Vector4(71f,-71f,71f,-61f),new Vector4(93f,-71f,93f,-46.5f),new Vector4(93f,-37.5f,93f,-18f)
            },
            new Vector4[]{
                new Vector4(8f,-48f,34.5f,-48f),new Vector4(-31f,-48f,-8f,-48f),new Vector4(-56f,-48f,-39f,-48f),new Vector4(39.5f,-48f,56f,-48f),new Vector4(-30.5f,-24f,-3f,-24f),
                new Vector4(-74f,-24f,-57.5f,-24f),new Vector4(61f,-24f,74f,-24f),new Vector4(3f,-24f,15f,-24f),new Vector4(23f,-24f,35f,-24f),new Vector4(-31f,1.5f,-3f,1.5f),
                new Vector4(32.5f,1.5f,53.5f,1.5f),new Vector4(-56f,1.5f,-39f,1.5f),new Vector4(3f,1.5f,18f,1.5f),new Vector4(56.5f,1.5f,67f,1.5f),new Vector4(-27.5f,30f,-4.5f,30f),
                new Vector4(32.5f,30f,55.5f,30f),new Vector4(3.5f,30f,20.5f,30f),new Vector4(-56f,30f,-42.5f,30f),new Vector4(60.5f,30f,74f,30f),new Vector4(-13f,54f,4f,54f),
                new Vector4(12f,54f,29.5f,54f),new Vector4(-74f,54f,-61f,54f),new Vector4(-53f,54f,-39.5f,54f),new Vector4(42.5f,54f,54f,54f),new Vector4(62f,54f,74f,54f),
                new Vector4(-58f,-22.5f,-58f,1f),new Vector4(-58f,7f,-58f,29f),new Vector4(-58f,-40.5f,-58f,-25.5f),new Vector4(-31f,31f,-31f,49f),new Vector4(-5f,31.5f,-5f,42f),
                new Vector4(17f,31.5f,17f,52.5f),new Vector4(17f,-46.5f,17f,-27f),new Vector4(17f,-19f,17f,0f),new Vector4(17f,3f,17f,18.5f),new Vector4(43.5f,31.5f,43.5f,52.5f),
                new Vector4(43.5f,11f,43.5f,28.5f),new Vector4(43.5f,-9f,43.5f,0f),new Vector4(68f,31.5f,68f,52.5f),new Vector4(68f,-22.5f,68f,-9.5f)
            },
            new Vector4[]{
                new Vector4(18f,-61f,47.5f,-61f),new Vector4(-80.5f,-61f,-51.5f,-61f),new Vector4(-43.5f,-61f,-14.5f,-61f),new Vector4(86.5f,-61f,104f,-61f),new Vector4(-9.5f,-61f,6f,-61f),
                new Vector4(-98.5f,-61f,-83.5f,-61f),new Vector4(71.5f,-61f,83.5f,-61f),new Vector4(25.5f,-31f,55.5f,-31f),new Vector4(65.5f,-31f,86f,-31f),new Vector4(-19.5f,-31f,-3.5f,-31f),
                new Vector4(4.5f,-31f,20.5f,-31f),new Vector4(-63.5f,-31f,-48f,-31f),new Vector4(-40f,-31f,-24.5f,-31f),new Vector4(-86f,-31f,-73.5f,-31f),new Vector4(-97f,-7f,-67.5f,-7f),
                new Vector4(75f,-7f,104f,-7f),new Vector4(45f,-7f,69f,-7f),new Vector4(-62.5f,-7f,-44f,-7f),new Vector4(-32f,-7f,-15f,-7f),new Vector4(-9f,-7f,8f,-7f),
                new Vector4(16f,-7f,33f,-7f),new Vector4(52.5f,15.5f,72f,15.5f),new Vector4(1.5f,15.5f,20.5f,15.5f),new Vector4(-19.5f,15.5f,-1.5f,15.5f),new Vector4(-104f,15.5f,-90.5f,15.5f),
                new Vector4(-82.5f,15.5f,-69f,15.5f),new Vector4(78f,15.5f,91.5f,15.5f),new Vector4(25.5f,15.5f,37.5f,15.5f),new Vector4(-36f,15.5f,-24.5f,15.5f),new Vector4(-59f,15.5f,-50f,15.5f),
                new Vector4(-13.5f,39.5f,8f,39.5f),new Vector4(16f,39.5f,37.5f,39.5f),new Vector4(-97f,39.5f,-78f,39.5f),new Vector4(-36f,39.5f,-19.5f,39.5f),new Vector4(-62f,39.5f,-50f,39.5f),
                new Vector4(52.5f,39.5f,62f,39.5f),new Vector4(-45.5f,64f,-17.5f,64f),new Vector4(49.5f,64f,73f,64f),new Vector4(81f,64f,104f,64f),new Vector4(17.5f,64f,40.5f,64f),
                new Vector4(-104f,64f,-81.5f,64f),new Vector4(-68.5f,64f,-58.5f,64f),new Vector4(-85f,15.5f,-85f,38f),new Vector4(-85f,41f,-85f,62.5f),new Vector4(-85f,-29.5f,-85f,-8.5f),
                new Vector4(-85f,-3.5f,-85f,12.5f),new Vector4(-55.5f,-59.5f,-55.5f,-32.5f),new Vector4(-55.5f,41f,-55.5f,53f),new Vector4(-55.5f,29f,-55.5f,38f),new Vector4(-32f,-59.5f,-32f,-32.5f),
                new Vector4(-32f,41f,-32f,62.5f),new Vector4(-7f,-59.5f,-7f,-48.5f),new Vector4(-7f,53.5f,-7f,64.5f),new Vector4(19f,-59.5f,19f,-32.5f),new Vector4(19f,41f,19f,62.5f),
                new Vector4(19f,-29.5f,19f,-8.5f),new Vector4(45.5f,48f,45.5f,61f),new Vector4(69f,-68f,69f,-54f),new Vector4(69f,-46f,69f,-32.5f),new Vector4(69f,17f,69f,28.5f),
                new Vector4(69f,53f,69f,62.5f),new Vector4(95f,35.5f,95f,55.5f),new Vector4(95f,-59.5f,95f,-47f),new Vector4(95f,-21f,95f,-8.5f)
            },
            new Vector4[]{
                new Vector4(-57f,-47f,-31.5f,-47f),new Vector4(-23.5f,-47f,2f,-47f),new Vector4(28.5f,-47f,51f,-47f),new Vector4(59f,-47f,82f,-47f),new Vector4(-82f,-47f,-69f,-47f),
                new Vector4(-40f,-17f,-11f,-17f),new Vector4(-5f,-17f,13f,-17f),new Vector4(-82f,-17f,-67.5f,-17f),new Vector4(-61.5f,-17f,-48f,-17f),new Vector4(50f,-17f,62f,-17f),
                new Vector4(70f,-17f,82f,-17f),new Vector4(-31f,4f,-11f,4f),new Vector4(1f,4f,19f,4f),new Vector4(25f,4f,43f,4f),new Vector4(51f,4f,69f,4f),
                new Vector4(-82f,4f,-64.5f,4f),new Vector4(-56.5f,4f,-39f,4f),new Vector4(-2f,28f,28.5f,28f),new Vector4(-67.5f,28f,-42f,28f),new Vector4(56.5f,28f,82f,28f),
                new Vector4(31.5f,28f,53.5f,28f),new Vector4(-28f,28f,-8f,28f),new Vector4(-62f,51f,-38f,51f),new Vector4(43.5f,51f,62f,51f),new Vector4(-13f,51f,0f,51f),
                new Vector4(8f,51f,21f,51f),new Vector4(-67.5f,5.5f,-67.5f,26.5f),new Vector4(-67.5f,-15.5f,-67.5f,2.5f),new Vector4(-67.5f,-34f,-67.5f,-18.5f),new Vector4(-39.5f,30f,-39.5f,49.5f),
                new Vector4(-39.5f,-45.5f,-39.5f,-27.5f),new Vector4(-39.5f,5.5f,-39.5f,22f),new Vector4(-39.5f,-15.5f,-39.5f,-5.5f),new Vector4(-19f,-45.5f,-19f,-18.5f),new Vector4(6f,29.5f,6f,54f),
                new Vector4(6f,-32f,6f,-18.5f),new Vector4(32f,32.5f,32f,54f),new Vector4(32f,-45.5f,32f,-25.5f),new Vector4(32f,-17.5f,32f,2.5f),new Vector4(57f,5.5f,57f,26.5f),
                new Vector4(57f,29.5f,57f,42.5f),new Vector4(57f,-54f,57f,-44.5f)
            }
        };
        static readonly Vector2[][] corridorSpawnsV7={
            new Vector2[]{
                new Vector2(96f,68f),new Vector2(-52f,68f),new Vector2(48f,-20f),new Vector2(28f,68f),new Vector2(8f,-4f),
                new Vector2(-96f,68f),new Vector2(-32f,-64f),new Vector2(44f,-68f),new Vector2(-44f,28f),new Vector2(96f,-20f),
                new Vector2(-20f,-28f),new Vector2(26f,-100f),new Vector2(-58f,-96f),new Vector2(-16f,68f),new Vector2(60f,64f),
                new Vector2(-56f,-40f),new Vector2(58f,-96f),new Vector2(28f,20f),new Vector2(72f,-8f),new Vector2(-60f,-68f),
                new Vector2(60f,-44f),new Vector2(80f,48f),new Vector2(-96f,4f),new Vector2(24f,-28f),new Vector2(20f,44f),
                new Vector2(-68f,48f),new Vector2(-8f,-68f),new Vector2(-34f,-108f),new Vector2(20f,-68f),new Vector2(52f,4f),
                new Vector2(-12f,8f),new Vector2(-72f,8f),new Vector2(-36f,52f),new Vector2(-26f,-136f),new Vector2(32f,-48f),
                new Vector2(-28f,-8f),new Vector2(68f,-68f),new Vector2(30f,-136f),new Vector2(-96f,44f),new Vector2(-16f,-48f),
                new Vector2(-36f,-44f),new Vector2(76f,-28f),new Vector2(0f,-24f),new Vector2(28f,-8f),new Vector2(4f,64f),
                new Vector2(-40f,-24f),new Vector2(96f,0f),new Vector2(-40f,8f),new Vector2(8f,16f),new Vector2(44f,52f),
                new Vector2(-72f,68f),new Vector2(-96f,-32f),new Vector2(6f,-108f),new Vector2(42f,-112f),new Vector2(96f,-68f),
                new Vector2(96f,-40f),new Vector2(-64f,-24f),new Vector2(-64f,24f),new Vector2(36f,36f),new Vector2(-28f,20f),
                new Vector2(-24f,40f),new Vector2(-84f,56f),new Vector2(68f,8f),new Vector2(76f,32f),new Vector2(96f,44f),
                new Vector2(-12f,52f),new Vector2(76f,68f),new Vector2(22f,-116f),new Vector2(-50f,-112f),new Vector2(-18f,-116f),
                new Vector2(-12f,-8f),new Vector2(-56f,8f),new Vector2(-52f,48f),new Vector2(-36f,68f),new Vector2(42f,-96f),
                new Vector2(-96f,-48f),new Vector2(-96f,20f),new Vector2(-68f,-8f),new Vector2(96f,28f),new Vector2(-68f,-56f),
                new Vector2(-52f,-56f),new Vector2(48f,-52f),new Vector2(-4f,-40f),new Vector2(60f,-28f),new Vector2(36f,4f),
                new Vector2(44f,24f),new Vector2(12f,32f),new Vector2(56f,44f),new Vector2(-34f,-124f),new Vector2(-42f,-96f),
                new Vector2(-26f,-96f),new Vector2(-96f,-12f),new Vector2(-96f,-68f),new Vector2(-84f,-4f)
            },
            new Vector2[]{
                new Vector2(-28f,54f),new Vector2(76f,-54f),new Vector2(-76f,54f),new Vector2(76f,54f),new Vector2(-76f,-54f),
                new Vector2(44f,-34f),new Vector2(20f,-6f),new Vector2(-40f,-54f),new Vector2(44f,54f),new Vector2(-52f,34f),
                new Vector2(8f,54f),new Vector2(-24f,26f),new Vector2(72f,26f),new Vector2(-76f,-26f),new Vector2(76f,-26f),
                new Vector2(28f,-54f),new Vector2(-16f,-50f),new Vector2(0f,18f),new Vector2(-76f,30f),new Vector2(-44f,10f),
                new Vector2(0f,-18f),new Vector2(52f,-54f),new Vector2(44f,-10f),new Vector2(24f,-26f),new Vector2(56f,38f),
                new Vector2(-12f,42f),new Vector2(-52f,54f),new Vector2(-52f,-38f),new Vector2(24f,46f),new Vector2(-32f,-6f),
                new Vector2(28f,10f),new Vector2(64f,-38f),new Vector2(-32f,-38f),new Vector2(-52f,-6f),new Vector2(4f,-2f),
                new Vector2(76f,10f),new Vector2(60f,14f),new Vector2(4f,34f),new Vector2(-60f,-54f),new Vector2(-76f,-10f),
                new Vector2(-28f,10f),new Vector2(40f,38f),new Vector2(60f,54f),new Vector2(0f,-54f),new Vector2(44f,6f),
                new Vector2(-12f,-34f),new Vector2(-60f,-26f),new Vector2(52f,-22f),new Vector2(76f,-10f),new Vector2(-64f,22f),
                new Vector2(-40f,42f)
            },
            new Vector2[]{
                new Vector2(74f,-71f),new Vector2(30f,-11f),new Vector2(-18f,-23f),new Vector2(-94f,69f),new Vector2(-34f,-67f),
                new Vector2(30f,69f),new Vector2(30f,-99f),new Vector2(54f,-39f),new Vector2(26f,29f),new Vector2(-46f,25f),
                new Vector2(-58f,-99f),new Vector2(-50f,-35f),new Vector2(-94f,-7f),new Vector2(-2f,69f),new Vector2(54f,9f),
                new Vector2(42f,-71f),new Vector2(-6f,5f),new Vector2(90f,-35f),new Vector2(-62f,69f),new Vector2(62f,69f),
                new Vector2(10f,-31f),new Vector2(58f,-103f),new Vector2(-22f,-139f),new Vector2(-34f,1f),new Vector2(78f,21f),
                new Vector2(-62f,-71f),new Vector2(-14f,-51f),new Vector2(30f,-47f),new Vector2(-74f,-27f),new Vector2(-34f,-111f),
                new Vector2(94f,69f),new Vector2(-82f,49f),new Vector2(14f,49f),new Vector2(62f,-15f),new Vector2(-94f,-35f),
                new Vector2(38f,49f),new Vector2(30f,-139f),new Vector2(-10f,-71f),new Vector2(26f,-119f),new Vector2(10f,-103f),
                new Vector2(-94f,-71f),new Vector2(58f,-59f),new Vector2(-50f,-55f),new Vector2(78f,-51f),new Vector2(-30f,-39f),
                new Vector2(-38f,-19f),new Vector2(10f,-7f),new Vector2(10f,17f),new Vector2(-50f,45f),new Vector2(-26f,41f),
                new Vector2(94f,9f),new Vector2(-78f,5f),new Vector2(94f,33f),new Vector2(-66f,29f),new Vector2(-66f,-43f),
                new Vector2(38f,-31f),new Vector2(46f,25f),new Vector2(-18f,61f),new Vector2(74f,-27f),new Vector2(22f,5f),
                new Vector2(46f,-115f),new Vector2(-18f,-119f),new Vector2(26f,-67f),new Vector2(90f,-67f),new Vector2(-50f,9f),
                new Vector2(-10f,21f),new Vector2(-50f,-115f),new Vector2(-78f,-71f),new Vector2(-54f,-19f),new Vector2(-94f,9f),
                new Vector2(10f,33f),new Vector2(-78f,69f),new Vector2(46f,69f),new Vector2(78f,69f),new Vector2(-34f,-127f),
                new Vector2(-2f,53f),new Vector2(90f,-19f),new Vector2(-2f,-115f),new Vector2(-94f,33f),new Vector2(42f,-55f),
                new Vector2(-6f,-31f),new Vector2(2f,-19f),new Vector2(46f,-19f),new Vector2(42f,-3f),new Vector2(66f,1f),
                new Vector2(34f,17f),new Vector2(-70f,57f),new Vector2(-42f,-99f),new Vector2(-26f,-99f),new Vector2(54f,53f),
                new Vector2(-10f,-131f)
            },
            new Vector2[]{
                new Vector2(-74f,-56f),new Vector2(30f,56f),new Vector2(74f,-56f),new Vector2(-22f,-56f),new Vector2(-50f,56f),
                new Vector2(74f,56f),new Vector2(42f,-52f),new Vector2(-74f,-12f),new Vector2(10f,32f),new Vector2(-38f,12f),
                new Vector2(-14f,-28f),new Vector2(14f,-8f),new Vector2(74f,-28f),new Vector2(38f,32f),new Vector2(-74f,48f),
                new Vector2(-50f,-44f),new Vector2(6f,56f),new Vector2(-38f,36f),new Vector2(74f,4f),new Vector2(-26f,-8f),
                new Vector2(22f,-56f),new Vector2(-70f,-36f),new Vector2(50f,52f),new Vector2(10f,12f),new Vector2(-22f,24f),
                new Vector2(34f,-32f),new Vector2(-54f,-4f),new Vector2(-30f,-40f),new Vector2(54f,-36f),new Vector2(-74f,8f),
                new Vector2(34f,-8f),new Vector2(58f,-4f),new Vector2(-30f,56f),new Vector2(2f,-20f),new Vector2(26f,20f),
                new Vector2(-10f,-44f),new Vector2(-6f,28f),new Vector2(-54f,40f),new Vector2(70f,40f),new Vector2(58f,-56f),
                new Vector2(74f,-12f),new Vector2(-54f,12f),new Vector2(54f,36f),new Vector2(-58f,-56f),new Vector2(-6f,-8f),
                new Vector2(-46f,24f)
            },
            new Vector2[]{
                new Vector2(-4f,-12f),new Vector2(104f,-4f),new Vector2(44f,4f),new Vector2(-104f,68f),new Vector2(-16f,-56f),
                new Vector2(-44f,4f),new Vector2(24f,-68f),new Vector2(12f,24f),new Vector2(-28f,36f),new Vector2(104f,-68f),
                new Vector2(36f,68f),new Vector2(-58f,-96f),new Vector2(58f,-96f),new Vector2(-36f,68f),new Vector2(28f,-24f),
                new Vector2(76f,12f),new Vector2(-100f,36f),new Vector2(26f,-100f),new Vector2(-104f,-24f),new Vector2(-32f,-28f),
                new Vector2(68f,-16f),new Vector2(-68f,-16f),new Vector2(104f,-32f),new Vector2(40f,32f),new Vector2(-40f,-68f),
                new Vector2(-16f,12f),new Vector2(-68f,20f),new Vector2(64f,-68f),new Vector2(-68f,-68f),new Vector2(104f,24f),
                new Vector2(104f,68f),new Vector2(-76f,68f),new Vector2(76f,68f),new Vector2(0f,-36f),new Vector2(-34f,-108f),
                new Vector2(16f,0f),new Vector2(-26f,-136f),new Vector2(32f,-48f),new Vector2(30f,-136f),new Vector2(4f,-64f),
                new Vector2(-36f,-48f),new Vector2(-8f,32f),new Vector2(84f,-68f),new Vector2(88f,-20f),new Vector2(-48f,-16f),
                new Vector2(48f,-16f),new Vector2(56f,20f),new Vector2(-80f,36f),new Vector2(-20f,56f),new Vector2(56f,68f),
                new Vector2(-104f,-68f),new Vector2(12f,44f),new Vector2(6f,-108f),new Vector2(42f,-112f),new Vector2(-52f,32f),
                new Vector2(16f,68f),new Vector2(-88f,-16f),new Vector2(-24f,-12f),new Vector2(-36f,20f),new Vector2(84f,28f),
                new Vector2(32f,48f),new Vector2(-92f,52f),new Vector2(-44f,52f),new Vector2(-76f,-36f),new Vector2(28f,12f),
                new Vector2(40f,-64f),new Vector2(100f,-52f),new Vector2(-20f,-40f),new Vector2(12f,-20f),new Vector2(80f,-4f),
                new Vector2(-72f,0f),new Vector2(60f,0f),new Vector2(92f,8f),new Vector2(-104f,20f),new Vector2(22f,-116f),
                new Vector2(-50f,-112f),new Vector2(-18f,-116f),new Vector2(-84f,-68f),new Vector2(-104f,-40f),new Vector2(-60f,68f),
                new Vector2(42f,-96f),new Vector2(48f,52f),new Vector2(-52f,-56f),new Vector2(-88f,20f),new Vector2(-76f,-52f),
                new Vector2(-104f,0f),new Vector2(-24f,-68f),new Vector2(-44f,-36f),new Vector2(40f,-36f),new Vector2(-60f,-28f),
                new Vector2(-12f,-28f),new Vector2(76f,-28f),new Vector2(-56f,-4f),new Vector2(32f,-4f),new Vector2(-28f,4f),
                new Vector2(-4f,4f),new Vector2(-56f,12f),new Vector2(24f,32f),new Vector2(-12f,68f),new Vector2(-34f,-124f),
                new Vector2(-42f,-96f),new Vector2(-26f,-96f),new Vector2(104f,40f),new Vector2(88f,60f)
            },
            new Vector2[]{
                new Vector2(-82f,54f),new Vector2(82f,-54f),new Vector2(-82f,-54f),new Vector2(82f,54f),new Vector2(22f,-54f),
                new Vector2(-34f,-54f),new Vector2(-18f,10f),new Vector2(46f,54f),new Vector2(14f,-2f),new Vector2(-58f,30f),
                new Vector2(54f,-46f),new Vector2(82f,-22f),new Vector2(-6f,-54f),new Vector2(-2f,54f),new Vector2(-70f,-30f),
                new Vector2(14f,-30f),new Vector2(-82f,22f),new Vector2(-50f,54f),new Vector2(78f,30f),new Vector2(-58f,-54f),
                new Vector2(-42f,10f),new Vector2(2f,18f),new Vector2(22f,54f),new Vector2(34f,-34f),new Vector2(-30f,-34f),
                new Vector2(62f,42f),new Vector2(-10f,34f),new Vector2(34f,2f),new Vector2(54f,2f),new Vector2(-50f,-34f),
                new Vector2(-26f,-10f),new Vector2(70f,-38f),new Vector2(66f,-14f),new Vector2(-2f,-10f),new Vector2(-26f,26f),
                new Vector2(38f,38f),new Vector2(-54f,-2f),new Vector2(22f,14f),new Vector2(-42f,34f),new Vector2(-78f,38f),
                new Vector2(-2f,-38f),new Vector2(30f,-18f),new Vector2(54f,-30f),new Vector2(-58f,14f),new Vector2(-66f,54f),
                new Vector2(66f,-54f),new Vector2(-82f,-38f),new Vector2(-82f,-22f),new Vector2(-58f,-22f),new Vector2(82f,-6f)
            }
        };
        static Rect CorridorFoot(Vector4 w)=>R(Mathf.Min(w.x,w.z)-.21f,Mathf.Min(w.y,w.w)-.21f,
                                               Mathf.Max(w.x,w.z)+.21f,Mathf.Max(w.y,w.w)+.21f);

        // These are physical architectural partitions, not billboards. Preserve existing
        // landmarks and machine footprints even when a later art pass changes the dressing.
        static bool CorridorFits(Rect r,float y)
        {
            foreach(var o in Obstacles(y))if(Inflate(o,.22f).Overlaps(r))return false;
            foreach(var stair in y< -2?BasementRises:Rises)
                if(Inflate(stair,2.0f).Overlaps(r))return false;
            foreach(var point in Loot)
                if(Mathf.Abs(point.y-.6f-y)<.15f&&Inflate(r,1.3f).Contains(new Vector2(point.x,point.z)))return false;
            foreach(var point in Spawns)
                if(Mathf.Abs(point.y-1-y)<.15f&&Inflate(r,3.0f).Contains(new Vector2(point.x,point.z)))return false;
            foreach(var point in new[]{Start,Crucible})
                if(Mathf.Abs(point.y-1-y)<.15f&&Inflate(r,4.0f).Contains(new Vector2(point.x,point.z)))return false;
            var floors=Floors(y);
            for(int i=0;i<5;i++)
                for(int j=0;j<3;j++)
                {
                    Vector2 q=new Vector2(Mathf.Lerp(r.xMin,r.xMax,i/4f),Mathf.Lerp(r.yMin,r.yMax,j/2f));
                    if(!floors.Exists(s=>q.x>=s.xMin&&q.x<=s.xMax&&q.y>=s.yMin&&q.y<=s.yMax))return false;
                }
            return true;
        }

        static void BuildCorridorsV7()
        {
            int accepted=0,planned=0;
            var owner=Root.GetComponent<CrestIndustrialDressingResources>();if(!owner)owner=Root.AddComponent<CrestIndustrialDressingResources>();
            // Same spatial-material batching as V6 dressing: each wall keeps one collider,
            // while all concrete/steel strips share a bounded number of render meshes.
            var batches=new Dictionary<(string cat,int color,int tier,int x,int z),DressingBatch>();
            void Visual(string name,Vector3 position,Vector3 size,int color,string category,int layer)
            {
                string cat=CrestIndustrialLook.ArtCategory(name,category,position);
                var key=(cat,color,layer,Mathf.FloorToInt(position.x/64f),Mathf.FloorToInt(position.z/64f));
                if(!batches.TryGetValue(key,out var batch)){batch=new DressingBatch(DressingPeriod(cat));batches.Add(key,batch);}
                batch.Add(new DressingCollider{name=name,p=position,s=size,rot=Quaternion.identity,shape=0},true);
            }
            for(int layer=0;layer<2;layer++)
            {
                float y=layer==0?0:BasementY;
                foreach(var w in corridorWallsV7[MapId*2+layer])
                {
                    planned++;Rect r=CorridorFoot(w);
                    if(!CorridorFits(r,y))continue;
                    float h=layer==0?4.05f:5.48f;
                    Vector3 size=new Vector3(r.width,h,r.height),center=new Vector3(r.center.x,y+h*.5f,r.center.y);
                    var wall=new GameObject("Industrial service partition collider");wall.transform.SetParent(geo,false);wall.transform.position=center;
                    wall.AddComponent<BoxCollider>().size=size;Unwalkable(wall);
                    Visual("Industrial service partition",center,size,Concrete,"wall",layer);
                    Obstacles(y).Add(r);
                    bool alongX=r.width>r.height;
                    // Ribbed steel coping and end sections, only a few visual meshes per wall.
                    // The thin trim extends only a few millimetres beyond the collider.
                    Vector3 cap=new Vector3(size.x+.028f,.18f,size.z+.028f);
                    Visual("Partition steel coping",new Vector3(center.x,y+h-.083f,center.z),cap,DarkSteel,"metal",layer);
                    foreach(float sign in new[]{-1f,1f})
                    {
                        var end=alongX?new Vector3(center.x+sign*(r.width*.5f-.16f),center.y,center.z):
                                       new Vector3(center.x,center.y,center.z+sign*(r.height*.5f-.16f));
                        var rib=alongX?new Vector3(.35f,h-.04f,r.height+.028f):new Vector3(r.width+.028f,h-.04f,.35f);
                        Visual("Partition vertical steel end",end,rib,Iron,"metal",layer);
                    }
                    // Strong horizontal material band helps route reading in low light. No
                    // additional blockers or light; the original wall owns all collision.
                    var strip=alongX?new Vector3(r.width-.65f,.14f,r.height+.012f):
                                      new Vector3(r.width+.012f,.14f,r.height-.65f);
                    Visual("Partition worn safety band",new Vector3(center.x,y+1.23f,center.z),strip,accent[MapId],"rust",layer);
                    // Remove stale flying navigation samples intersecting the new solid.
                    AirNodes.RemoveAll(a=>a.y>=y&&a.y<=y+h+.7f&&Inflate(r,.85f).Contains(new Vector2(a.x,a.z)));
                    accepted++;
                }
            }
            foreach(var item in batches)
            {
                var key=item.Key;var mesh=owner.Own(item.Value.Build("SC mapped Factory corridor "+key.cat,true));
                if(mesh.vertexCount==0)continue;
                var go=new GameObject($"Factory partitions [{key.tier}:{key.x},{key.z}] {key.cat}");go.transform.SetParent(geo,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>();
                CrestIndustrialLook.Apply(go,key.color,key.cat);
            }
            Debug.Log($"Sector Crest corridor partitions {MapId}: {accepted}/{planned}, {batches.Count} spatial material chunks");
        }
        static void AddCorridorSpawnsV7()
        {
            int count=0;
            void Add(Vector2 q,float y)
            {
                var feet=new Vector3(q.x,y,q.y);var point=feet+Vector3.up;
                // Fail closed on any invalid point. Do not silently search into a different room
                // or replace the original broad boss/gate anchors.
                if(!ClearPoint(feet,1.55f)||IsNearFissure(feet,3.0f))return;
                if(Spawns.Exists(p=>(p-point).sqrMagnitude<16f)||gatedSpawns.Exists(p=>(p-point).sqrMagnitude<16f))return;
                Spawns.Add(point);count++;
            }
            for(int layer=0;layer<2;layer++)
            {
                float y=layer==0?0:BasementY;
                foreach(var p in corridorSpawnsV7[MapId*2+layer])Add(p,y);
            }
            // Upper catwalks retain their original anchors, and add local regular spawn
            // options for players holding a gallery. The server still rejects visible points.
            foreach(var r in Gallery)
                for(float x=r.xMin+3f;x<r.xMax-2f;x+=14f)
                    for(float z=r.yMin+3f;z<r.yMax-2f;z+=14f)
                        Add(new Vector2(x,z),Deck);
            Debug.Log($"Sector Crest corridor open spawns {MapId}: +{count}");
        }
    }
}
