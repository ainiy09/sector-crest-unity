using UnityEngine;
using System.Collections.Generic;
namespace SectorCrest.FullGame
{
    internal sealed class CrestSoundBank : MonoBehaviour
    {
        const string Root="SCBank/";
        static readonly Dictionary<string,string[]> paths=new Dictionary<string,string[]>{
            {"acid_puddle_loop",new string[]{"SFX/01_Creatures/acid_puddle_loop"}},
            {"acid_spit",new string[]{"SFX/01_Creatures/acid_spit_01", "SFX/01_Creatures/acid_spit_02", "SFX/01_Creatures/acid_spit_03", "SFX/01_Creatures/acid_spit_04"}},
            {"acid_splash",new string[]{"SFX/01_Creatures/acid_splash_01", "SFX/01_Creatures/acid_splash_02", "SFX/01_Creatures/acid_splash_03"}},
            {"ground_slam_boss",new string[]{"SFX/01_Creatures/ground_slam_boss_01", "SFX/01_Creatures/ground_slam_boss_02", "SFX/01_Creatures/ground_slam_boss_03"}},
            {"ground_slam_mob",new string[]{"SFX/01_Creatures/ground_slam_mob_01", "SFX/01_Creatures/ground_slam_mob_02", "SFX/01_Creatures/ground_slam_mob_03"}},
            {"screecher_buff",new string[]{"SFX/01_Creatures/screecher_buff_01", "SFX/01_Creatures/screecher_buff_02", "SFX/01_Creatures/screecher_buff_03"}},
            {"screecher_damage",new string[]{"SFX/01_Creatures/screecher_damage_01", "SFX/01_Creatures/screecher_damage_02", "SFX/01_Creatures/screecher_damage_03"}},
            {"seismic_wave",new string[]{"SFX/01_Creatures/seismic_wave_01", "SFX/01_Creatures/seismic_wave_02", "SFX/01_Creatures/seismic_wave_03"}},
            {"pickup_ammo",new string[]{"SFX/02_Pickups/pickup_ammo_01", "SFX/02_Pickups/pickup_ammo_02"}},
            {"pickup_armor",new string[]{"SFX/02_Pickups/pickup_armor_01", "SFX/02_Pickups/pickup_armor_02"}},
            {"pickup_medkit",new string[]{"SFX/02_Pickups/pickup_medkit_01", "SFX/02_Pickups/pickup_medkit_02"}},
            {"pickup_weapon",new string[]{"SFX/02_Pickups/pickup_weapon_01", "SFX/02_Pickups/pickup_weapon_02"}},
            {"granit_action",new string[]{"SFX/03_Weapons/granit/Mechanics/granit_action_01", "SFX/03_Weapons/granit/Mechanics/granit_action_02", "SFX/03_Weapons/granit/Mechanics/granit_action_03", "SFX/03_Weapons/granit/Mechanics/granit_action_04"}},
            {"granit_reload_check",new string[]{"SFX/03_Weapons/granit/Reload/granit_reload_check_01", "SFX/03_Weapons/granit/Reload/granit_reload_check_02", "SFX/03_Weapons/granit/Reload/granit_reload_check_03"}},
            {"granit_reload_out",new string[]{"SFX/03_Weapons/granit/Reload/granit_reload_out_01", "SFX/03_Weapons/granit/Reload/granit_reload_out_02", "SFX/03_Weapons/granit/Reload/granit_reload_out_03"}},
            {"granit_reload_release",new string[]{"SFX/03_Weapons/granit/Reload/granit_reload_release_01", "SFX/03_Weapons/granit/Reload/granit_reload_release_02", "SFX/03_Weapons/granit/Reload/granit_reload_release_03"}},
            {"granit_reload_seat",new string[]{"SFX/03_Weapons/granit/Reload/granit_reload_seat_01", "SFX/03_Weapons/granit/Reload/granit_reload_seat_02", "SFX/03_Weapons/granit/Reload/granit_reload_seat_03"}},
            {"granit_explosion",new string[]{"SFX/03_Weapons/granit/granit_explosion_01", "SFX/03_Weapons/granit/granit_explosion_02", "SFX/03_Weapons/granit/granit_explosion_03", "SFX/03_Weapons/granit/granit_explosion_04"}},
            {"granit_shot",new string[]{"SFX/03_Weapons/granit/granit_shot_01", "SFX/03_Weapons/granit/granit_shot_02", "SFX/03_Weapons/granit/granit_shot_03", "SFX/03_Weapons/granit/granit_shot_04"}},
            {"grom_action",new string[]{"SFX/03_Weapons/grom/Mechanics/grom_action_01", "SFX/03_Weapons/grom/Mechanics/grom_action_02", "SFX/03_Weapons/grom/Mechanics/grom_action_03", "SFX/03_Weapons/grom/Mechanics/grom_action_04"}},
            {"grom_reload_check",new string[]{"SFX/03_Weapons/grom/Reload/grom_reload_check_01", "SFX/03_Weapons/grom/Reload/grom_reload_check_02", "SFX/03_Weapons/grom/Reload/grom_reload_check_03"}},
            {"grom_reload_out",new string[]{"SFX/03_Weapons/grom/Reload/grom_reload_out_01", "SFX/03_Weapons/grom/Reload/grom_reload_out_02", "SFX/03_Weapons/grom/Reload/grom_reload_out_03"}},
            {"grom_reload_release",new string[]{"SFX/03_Weapons/grom/Reload/grom_reload_release_01", "SFX/03_Weapons/grom/Reload/grom_reload_release_02", "SFX/03_Weapons/grom/Reload/grom_reload_release_03"}},
            {"grom_reload_seat",new string[]{"SFX/03_Weapons/grom/Reload/grom_reload_seat_01", "SFX/03_Weapons/grom/Reload/grom_reload_seat_02", "SFX/03_Weapons/grom/Reload/grom_reload_seat_03"}},
            {"grom_shot",new string[]{"SFX/03_Weapons/grom/grom_shot_01", "SFX/03_Weapons/grom/grom_shot_02", "SFX/03_Weapons/grom/grom_shot_03", "SFX/03_Weapons/grom/grom_shot_04"}},
            {"grozovoy-kontur_action",new string[]{"SFX/03_Weapons/grozovoy-kontur/Mechanics/grozovoy-kontur_action_01", "SFX/03_Weapons/grozovoy-kontur/Mechanics/grozovoy-kontur_action_02", "SFX/03_Weapons/grozovoy-kontur/Mechanics/grozovoy-kontur_action_03", "SFX/03_Weapons/grozovoy-kontur/Mechanics/grozovoy-kontur_action_04"}},
            {"grozovoy-kontur_reload_check",new string[]{"SFX/03_Weapons/grozovoy-kontur/Reload/grozovoy-kontur_reload_check_01", "SFX/03_Weapons/grozovoy-kontur/Reload/grozovoy-kontur_reload_check_02", "SFX/03_Weapons/grozovoy-kontur/Reload/grozovoy-kontur_reload_check_03"}},
            {"grozovoy-kontur_reload_out",new string[]{"SFX/03_Weapons/grozovoy-kontur/Reload/grozovoy-kontur_reload_out_01", "SFX/03_Weapons/grozovoy-kontur/Reload/grozovoy-kontur_reload_out_02", "SFX/03_Weapons/grozovoy-kontur/Reload/grozovoy-kontur_reload_out_03"}},
            {"grozovoy-kontur_reload_release",new string[]{"SFX/03_Weapons/grozovoy-kontur/Reload/grozovoy-kontur_reload_release_01", "SFX/03_Weapons/grozovoy-kontur/Reload/grozovoy-kontur_reload_release_02", "SFX/03_Weapons/grozovoy-kontur/Reload/grozovoy-kontur_reload_release_03"}},
            {"grozovoy-kontur_reload_seat",new string[]{"SFX/03_Weapons/grozovoy-kontur/Reload/grozovoy-kontur_reload_seat_01", "SFX/03_Weapons/grozovoy-kontur/Reload/grozovoy-kontur_reload_seat_02", "SFX/03_Weapons/grozovoy-kontur/Reload/grozovoy-kontur_reload_seat_03"}},
            {"grozovoy-kontur_chain",new string[]{"SFX/03_Weapons/grozovoy-kontur/grozovoy-kontur_chain_01", "SFX/03_Weapons/grozovoy-kontur/grozovoy-kontur_chain_02", "SFX/03_Weapons/grozovoy-kontur/grozovoy-kontur_chain_03", "SFX/03_Weapons/grozovoy-kontur/grozovoy-kontur_chain_04"}},
            {"grozovoy-kontur_shot",new string[]{"SFX/03_Weapons/grozovoy-kontur/grozovoy-kontur_shot_01", "SFX/03_Weapons/grozovoy-kontur/grozovoy-kontur_shot_02", "SFX/03_Weapons/grozovoy-kontur/grozovoy-kontur_shot_03", "SFX/03_Weapons/grozovoy-kontur/grozovoy-kontur_shot_04"}},
            {"impuls_action",new string[]{"SFX/03_Weapons/impuls/Mechanics/impuls_action_01", "SFX/03_Weapons/impuls/Mechanics/impuls_action_02", "SFX/03_Weapons/impuls/Mechanics/impuls_action_03", "SFX/03_Weapons/impuls/Mechanics/impuls_action_04", "SFX/03_Weapons/impuls/Mechanics/impuls_action_05", "SFX/03_Weapons/impuls/Mechanics/impuls_action_06"}},
            {"impuls_reload_check",new string[]{"SFX/03_Weapons/impuls/Reload/impuls_reload_check_01", "SFX/03_Weapons/impuls/Reload/impuls_reload_check_02", "SFX/03_Weapons/impuls/Reload/impuls_reload_check_03"}},
            {"impuls_reload_out",new string[]{"SFX/03_Weapons/impuls/Reload/impuls_reload_out_01", "SFX/03_Weapons/impuls/Reload/impuls_reload_out_02", "SFX/03_Weapons/impuls/Reload/impuls_reload_out_03"}},
            {"impuls_reload_release",new string[]{"SFX/03_Weapons/impuls/Reload/impuls_reload_release_01", "SFX/03_Weapons/impuls/Reload/impuls_reload_release_02", "SFX/03_Weapons/impuls/Reload/impuls_reload_release_03"}},
            {"impuls_reload_seat",new string[]{"SFX/03_Weapons/impuls/Reload/impuls_reload_seat_01", "SFX/03_Weapons/impuls/Reload/impuls_reload_seat_02", "SFX/03_Weapons/impuls/Reload/impuls_reload_seat_03"}},
            {"impuls_shot",new string[]{"SFX/03_Weapons/impuls/impuls_shot_01", "SFX/03_Weapons/impuls/impuls_shot_02", "SFX/03_Weapons/impuls/impuls_shot_03", "SFX/03_Weapons/impuls/impuls_shot_04", "SFX/03_Weapons/impuls/impuls_shot_05", "SFX/03_Weapons/impuls/impuls_shot_06"}},
            {"iskra_action",new string[]{"SFX/03_Weapons/iskra/Mechanics/iskra_action_01", "SFX/03_Weapons/iskra/Mechanics/iskra_action_02", "SFX/03_Weapons/iskra/Mechanics/iskra_action_03", "SFX/03_Weapons/iskra/Mechanics/iskra_action_04"}},
            {"iskra_reload_check",new string[]{"SFX/03_Weapons/iskra/Reload/iskra_reload_check_01", "SFX/03_Weapons/iskra/Reload/iskra_reload_check_02", "SFX/03_Weapons/iskra/Reload/iskra_reload_check_03"}},
            {"iskra_reload_out",new string[]{"SFX/03_Weapons/iskra/Reload/iskra_reload_out_01", "SFX/03_Weapons/iskra/Reload/iskra_reload_out_02", "SFX/03_Weapons/iskra/Reload/iskra_reload_out_03"}},
            {"iskra_reload_release",new string[]{"SFX/03_Weapons/iskra/Reload/iskra_reload_release_01", "SFX/03_Weapons/iskra/Reload/iskra_reload_release_02", "SFX/03_Weapons/iskra/Reload/iskra_reload_release_03"}},
            {"iskra_reload_seat",new string[]{"SFX/03_Weapons/iskra/Reload/iskra_reload_seat_01", "SFX/03_Weapons/iskra/Reload/iskra_reload_seat_02", "SFX/03_Weapons/iskra/Reload/iskra_reload_seat_03"}},
            {"iskra_shot",new string[]{"SFX/03_Weapons/iskra/iskra_shot_01", "SFX/03_Weapons/iskra/iskra_shot_02", "SFX/03_Weapons/iskra/iskra_shot_03", "SFX/03_Weapons/iskra/iskra_shot_04"}},
            {"kriostaz_action",new string[]{"SFX/03_Weapons/kriostaz/Mechanics/kriostaz_action_01", "SFX/03_Weapons/kriostaz/Mechanics/kriostaz_action_02", "SFX/03_Weapons/kriostaz/Mechanics/kriostaz_action_03", "SFX/03_Weapons/kriostaz/Mechanics/kriostaz_action_04", "SFX/03_Weapons/kriostaz/Mechanics/kriostaz_action_05", "SFX/03_Weapons/kriostaz/Mechanics/kriostaz_action_06"}},
            {"kriostaz_reload_check",new string[]{"SFX/03_Weapons/kriostaz/Reload/kriostaz_reload_check_01", "SFX/03_Weapons/kriostaz/Reload/kriostaz_reload_check_02", "SFX/03_Weapons/kriostaz/Reload/kriostaz_reload_check_03"}},
            {"kriostaz_reload_out",new string[]{"SFX/03_Weapons/kriostaz/Reload/kriostaz_reload_out_01", "SFX/03_Weapons/kriostaz/Reload/kriostaz_reload_out_02", "SFX/03_Weapons/kriostaz/Reload/kriostaz_reload_out_03"}},
            {"kriostaz_reload_release",new string[]{"SFX/03_Weapons/kriostaz/Reload/kriostaz_reload_release_01", "SFX/03_Weapons/kriostaz/Reload/kriostaz_reload_release_02", "SFX/03_Weapons/kriostaz/Reload/kriostaz_reload_release_03"}},
            {"kriostaz_reload_seat",new string[]{"SFX/03_Weapons/kriostaz/Reload/kriostaz_reload_seat_01", "SFX/03_Weapons/kriostaz/Reload/kriostaz_reload_seat_02", "SFX/03_Weapons/kriostaz/Reload/kriostaz_reload_seat_03"}},
            {"kriostaz_impact",new string[]{"SFX/03_Weapons/kriostaz/kriostaz_impact_01", "SFX/03_Weapons/kriostaz/kriostaz_impact_02", "SFX/03_Weapons/kriostaz/kriostaz_impact_03", "SFX/03_Weapons/kriostaz/kriostaz_impact_04"}},
            {"kriostaz_shot",new string[]{"SFX/03_Weapons/kriostaz/kriostaz_shot_01", "SFX/03_Weapons/kriostaz/kriostaz_shot_02", "SFX/03_Weapons/kriostaz/kriostaz_shot_03", "SFX/03_Weapons/kriostaz/kriostaz_shot_04", "SFX/03_Weapons/kriostaz/kriostaz_shot_05", "SFX/03_Weapons/kriostaz/kriostaz_shot_06"}},
            {"peklo_reload_check",new string[]{"SFX/03_Weapons/peklo/Reload/peklo_reload_check_01", "SFX/03_Weapons/peklo/Reload/peklo_reload_check_02", "SFX/03_Weapons/peklo/Reload/peklo_reload_check_03"}},
            {"peklo_reload_out",new string[]{"SFX/03_Weapons/peklo/Reload/peklo_reload_out_01", "SFX/03_Weapons/peklo/Reload/peklo_reload_out_02", "SFX/03_Weapons/peklo/Reload/peklo_reload_out_03"}},
            {"peklo_reload_release",new string[]{"SFX/03_Weapons/peklo/Reload/peklo_reload_release_01", "SFX/03_Weapons/peklo/Reload/peklo_reload_release_02", "SFX/03_Weapons/peklo/Reload/peklo_reload_release_03"}},
            {"peklo_reload_seat",new string[]{"SFX/03_Weapons/peklo/Reload/peklo_reload_seat_01", "SFX/03_Weapons/peklo/Reload/peklo_reload_seat_02", "SFX/03_Weapons/peklo/Reload/peklo_reload_seat_03"}},
            {"peklo_loop",new string[]{"SFX/03_Weapons/peklo/peklo_loop"}},
            {"peklo_start",new string[]{"SFX/03_Weapons/peklo/peklo_start_01", "SFX/03_Weapons/peklo/peklo_start_02", "SFX/03_Weapons/peklo/peklo_start_03", "SFX/03_Weapons/peklo/peklo_start_04"}},
            {"peklo_stop",new string[]{"SFX/03_Weapons/peklo/peklo_stop_01", "SFX/03_Weapons/peklo/peklo_stop_02", "SFX/03_Weapons/peklo/peklo_stop_03", "SFX/03_Weapons/peklo/peklo_stop_04"}},
            {"plazmator_action",new string[]{"SFX/03_Weapons/plazmator/Mechanics/plazmator_action_01", "SFX/03_Weapons/plazmator/Mechanics/plazmator_action_02", "SFX/03_Weapons/plazmator/Mechanics/plazmator_action_03", "SFX/03_Weapons/plazmator/Mechanics/plazmator_action_04"}},
            {"plazmator_reload_check",new string[]{"SFX/03_Weapons/plazmator/Reload/plazmator_reload_check_01", "SFX/03_Weapons/plazmator/Reload/plazmator_reload_check_02", "SFX/03_Weapons/plazmator/Reload/plazmator_reload_check_03"}},
            {"plazmator_reload_out",new string[]{"SFX/03_Weapons/plazmator/Reload/plazmator_reload_out_01", "SFX/03_Weapons/plazmator/Reload/plazmator_reload_out_02", "SFX/03_Weapons/plazmator/Reload/plazmator_reload_out_03"}},
            {"plazmator_reload_release",new string[]{"SFX/03_Weapons/plazmator/Reload/plazmator_reload_release_01", "SFX/03_Weapons/plazmator/Reload/plazmator_reload_release_02", "SFX/03_Weapons/plazmator/Reload/plazmator_reload_release_03"}},
            {"plazmator_reload_seat",new string[]{"SFX/03_Weapons/plazmator/Reload/plazmator_reload_seat_01", "SFX/03_Weapons/plazmator/Reload/plazmator_reload_seat_02", "SFX/03_Weapons/plazmator/Reload/plazmator_reload_seat_03"}},
            {"plazmator_impact",new string[]{"SFX/03_Weapons/plazmator/plazmator_impact_01", "SFX/03_Weapons/plazmator/plazmator_impact_02", "SFX/03_Weapons/plazmator/plazmator_impact_03", "SFX/03_Weapons/plazmator/plazmator_impact_04"}},
            {"plazmator_shot",new string[]{"SFX/03_Weapons/plazmator/plazmator_shot_01", "SFX/03_Weapons/plazmator/plazmator_shot_02", "SFX/03_Weapons/plazmator/plazmator_shot_03", "SFX/03_Weapons/plazmator/plazmator_shot_04"}},
            {"razlom_action",new string[]{"SFX/03_Weapons/razlom/Mechanics/razlom_action_01", "SFX/03_Weapons/razlom/Mechanics/razlom_action_02", "SFX/03_Weapons/razlom/Mechanics/razlom_action_03", "SFX/03_Weapons/razlom/Mechanics/razlom_action_04"}},
            {"razlom_reload_check",new string[]{"SFX/03_Weapons/razlom/Reload/razlom_reload_check_01", "SFX/03_Weapons/razlom/Reload/razlom_reload_check_02", "SFX/03_Weapons/razlom/Reload/razlom_reload_check_03"}},
            {"razlom_reload_out",new string[]{"SFX/03_Weapons/razlom/Reload/razlom_reload_out_01", "SFX/03_Weapons/razlom/Reload/razlom_reload_out_02", "SFX/03_Weapons/razlom/Reload/razlom_reload_out_03"}},
            {"razlom_reload_release",new string[]{"SFX/03_Weapons/razlom/Reload/razlom_reload_release_01", "SFX/03_Weapons/razlom/Reload/razlom_reload_release_02", "SFX/03_Weapons/razlom/Reload/razlom_reload_release_03"}},
            {"razlom_reload_seat",new string[]{"SFX/03_Weapons/razlom/Reload/razlom_reload_seat_01", "SFX/03_Weapons/razlom/Reload/razlom_reload_seat_02", "SFX/03_Weapons/razlom/Reload/razlom_reload_seat_03"}},
            {"razlom_shot",new string[]{"SFX/03_Weapons/razlom/razlom_shot_01", "SFX/03_Weapons/razlom/razlom_shot_02", "SFX/03_Weapons/razlom/razlom_shot_03", "SFX/03_Weapons/razlom/razlom_shot_04"}},
            {"relsa_action",new string[]{"SFX/03_Weapons/relsa/Mechanics/relsa_action_01", "SFX/03_Weapons/relsa/Mechanics/relsa_action_02", "SFX/03_Weapons/relsa/Mechanics/relsa_action_03", "SFX/03_Weapons/relsa/Mechanics/relsa_action_04"}},
            {"relsa_reload_check",new string[]{"SFX/03_Weapons/relsa/Reload/relsa_reload_check_01", "SFX/03_Weapons/relsa/Reload/relsa_reload_check_02", "SFX/03_Weapons/relsa/Reload/relsa_reload_check_03"}},
            {"relsa_reload_out",new string[]{"SFX/03_Weapons/relsa/Reload/relsa_reload_out_01", "SFX/03_Weapons/relsa/Reload/relsa_reload_out_02", "SFX/03_Weapons/relsa/Reload/relsa_reload_out_03"}},
            {"relsa_reload_release",new string[]{"SFX/03_Weapons/relsa/Reload/relsa_reload_release_01", "SFX/03_Weapons/relsa/Reload/relsa_reload_release_02", "SFX/03_Weapons/relsa/Reload/relsa_reload_release_03"}},
            {"relsa_reload_seat",new string[]{"SFX/03_Weapons/relsa/Reload/relsa_reload_seat_01", "SFX/03_Weapons/relsa/Reload/relsa_reload_seat_02", "SFX/03_Weapons/relsa/Reload/relsa_reload_seat_03"}},
            {"relsa_shot",new string[]{"SFX/03_Weapons/relsa/relsa_shot_01", "SFX/03_Weapons/relsa/relsa_shot_02", "SFX/03_Weapons/relsa/relsa_shot_03", "SFX/03_Weapons/relsa/relsa_shot_04"}},
            {"shmel_action",new string[]{"SFX/03_Weapons/shmel/Mechanics/shmel_action_01", "SFX/03_Weapons/shmel/Mechanics/shmel_action_02", "SFX/03_Weapons/shmel/Mechanics/shmel_action_03", "SFX/03_Weapons/shmel/Mechanics/shmel_action_04", "SFX/03_Weapons/shmel/Mechanics/shmel_action_05", "SFX/03_Weapons/shmel/Mechanics/shmel_action_06"}},
            {"shmel_reload_check",new string[]{"SFX/03_Weapons/shmel/Reload/shmel_reload_check_01", "SFX/03_Weapons/shmel/Reload/shmel_reload_check_02", "SFX/03_Weapons/shmel/Reload/shmel_reload_check_03"}},
            {"shmel_reload_out",new string[]{"SFX/03_Weapons/shmel/Reload/shmel_reload_out_01", "SFX/03_Weapons/shmel/Reload/shmel_reload_out_02", "SFX/03_Weapons/shmel/Reload/shmel_reload_out_03"}},
            {"shmel_reload_release",new string[]{"SFX/03_Weapons/shmel/Reload/shmel_reload_release_01", "SFX/03_Weapons/shmel/Reload/shmel_reload_release_02", "SFX/03_Weapons/shmel/Reload/shmel_reload_release_03"}},
            {"shmel_reload_seat",new string[]{"SFX/03_Weapons/shmel/Reload/shmel_reload_seat_01", "SFX/03_Weapons/shmel/Reload/shmel_reload_seat_02", "SFX/03_Weapons/shmel/Reload/shmel_reload_seat_03"}},
            {"shmel_shot",new string[]{"SFX/03_Weapons/shmel/shmel_shot_01", "SFX/03_Weapons/shmel/shmel_shot_02", "SFX/03_Weapons/shmel/shmel_shot_03", "SFX/03_Weapons/shmel/shmel_shot_04", "SFX/03_Weapons/shmel/shmel_shot_05", "SFX/03_Weapons/shmel/shmel_shot_06"}},
            {"vihr_action",new string[]{"SFX/03_Weapons/vihr/Mechanics/vihr_action_01", "SFX/03_Weapons/vihr/Mechanics/vihr_action_02", "SFX/03_Weapons/vihr/Mechanics/vihr_action_03", "SFX/03_Weapons/vihr/Mechanics/vihr_action_04", "SFX/03_Weapons/vihr/Mechanics/vihr_action_05", "SFX/03_Weapons/vihr/Mechanics/vihr_action_06"}},
            {"vihr_reload_check",new string[]{"SFX/03_Weapons/vihr/Reload/vihr_reload_check_01", "SFX/03_Weapons/vihr/Reload/vihr_reload_check_02", "SFX/03_Weapons/vihr/Reload/vihr_reload_check_03"}},
            {"vihr_reload_out",new string[]{"SFX/03_Weapons/vihr/Reload/vihr_reload_out_01", "SFX/03_Weapons/vihr/Reload/vihr_reload_out_02", "SFX/03_Weapons/vihr/Reload/vihr_reload_out_03"}},
            {"vihr_reload_release",new string[]{"SFX/03_Weapons/vihr/Reload/vihr_reload_release_01", "SFX/03_Weapons/vihr/Reload/vihr_reload_release_02", "SFX/03_Weapons/vihr/Reload/vihr_reload_release_03"}},
            {"vihr_reload_seat",new string[]{"SFX/03_Weapons/vihr/Reload/vihr_reload_seat_01", "SFX/03_Weapons/vihr/Reload/vihr_reload_seat_02", "SFX/03_Weapons/vihr/Reload/vihr_reload_seat_03"}},
            {"vihr_shot",new string[]{"SFX/03_Weapons/vihr/vihr_shot_01", "SFX/03_Weapons/vihr/vihr_shot_02", "SFX/03_Weapons/vihr/vihr_shot_03", "SFX/03_Weapons/vihr/vihr_shot_04", "SFX/03_Weapons/vihr/vihr_shot_05", "SFX/03_Weapons/vihr/vihr_shot_06"}},
            {"impact_concrete",new string[]{"SFX/04_Impacts/impact_concrete_01", "SFX/04_Impacts/impact_concrete_02", "SFX/04_Impacts/impact_concrete_03", "SFX/04_Impacts/impact_concrete_04"}},
            {"impact_metal",new string[]{"SFX/04_Impacts/impact_metal_01", "SFX/04_Impacts/impact_metal_02", "SFX/04_Impacts/impact_metal_03", "SFX/04_Impacts/impact_metal_04"}},
            {"impact_soft",new string[]{"SFX/04_Impacts/impact_soft_01", "SFX/04_Impacts/impact_soft_02", "SFX/04_Impacts/impact_soft_03", "SFX/04_Impacts/impact_soft_04"}},
            {"biohead/ability_dive",new string[]{"Voices/01_Infected/biohead/ability_dive-00", "Voices/01_Infected/biohead/ability_dive-01", "Voices/01_Infected/biohead/ability_dive-02"}},
            {"biohead/ability_wing_hit",new string[]{"Voices/01_Infected/biohead/ability_wing_hit-00", "Voices/01_Infected/biohead/ability_wing_hit-01", "Voices/01_Infected/biohead/ability_wing_hit-02"}},
            {"biohead/ambient",new string[]{"Voices/01_Infected/biohead/ambient-00", "Voices/01_Infected/biohead/ambient-01", "Voices/01_Infected/biohead/ambient-02", "Voices/01_Infected/biohead/ambient-03", "Voices/01_Infected/biohead/ambient-04", "Voices/01_Infected/biohead/ambient-05"}},
            {"biohead/attack",new string[]{"Voices/01_Infected/biohead/attack-00", "Voices/01_Infected/biohead/attack-01", "Voices/01_Infected/biohead/attack-02", "Voices/01_Infected/biohead/attack-03"}},
            {"biohead/dead",new string[]{"Voices/01_Infected/biohead/dead-00", "Voices/01_Infected/biohead/dead-01", "Voices/01_Infected/biohead/dead-02"}},
            {"biohead/hit",new string[]{"Voices/01_Infected/biohead/hit-00", "Voices/01_Infected/biohead/hit-01", "Voices/01_Infected/biohead/hit-02", "Voices/01_Infected/biohead/hit-03"}},
            {"bomber/ability_fuse",new string[]{"Voices/01_Infected/bomber/ability_fuse-00", "Voices/01_Infected/bomber/ability_fuse-01", "Voices/01_Infected/bomber/ability_fuse-02"}},
            {"bomber/ability_rupture",new string[]{"Voices/01_Infected/bomber/ability_rupture-00", "Voices/01_Infected/bomber/ability_rupture-01", "Voices/01_Infected/bomber/ability_rupture-02"}},
            {"bomber/ambient",new string[]{"Voices/01_Infected/bomber/ambient-00", "Voices/01_Infected/bomber/ambient-01", "Voices/01_Infected/bomber/ambient-02", "Voices/01_Infected/bomber/ambient-03", "Voices/01_Infected/bomber/ambient-04", "Voices/01_Infected/bomber/ambient-05"}},
            {"bomber/attack",new string[]{"Voices/01_Infected/bomber/attack-00", "Voices/01_Infected/bomber/attack-01", "Voices/01_Infected/bomber/attack-02", "Voices/01_Infected/bomber/attack-03"}},
            {"bomber/dead",new string[]{"Voices/01_Infected/bomber/dead-00", "Voices/01_Infected/bomber/dead-01", "Voices/01_Infected/bomber/dead-02"}},
            {"bomber/hit",new string[]{"Voices/01_Infected/bomber/hit-00", "Voices/01_Infected/bomber/hit-01", "Voices/01_Infected/bomber/hit-02", "Voices/01_Infected/bomber/hit-03"}},
            {"brood/ability_hatch",new string[]{"Voices/01_Infected/brood/ability_hatch-00", "Voices/01_Infected/brood/ability_hatch-01", "Voices/01_Infected/brood/ability_hatch-02"}},
            {"brood/ability_jump",new string[]{"Voices/01_Infected/brood/ability_jump-00", "Voices/01_Infected/brood/ability_jump-01", "Voices/01_Infected/brood/ability_jump-02"}},
            {"brood/ambient",new string[]{"Voices/01_Infected/brood/ambient-00", "Voices/01_Infected/brood/ambient-01", "Voices/01_Infected/brood/ambient-02", "Voices/01_Infected/brood/ambient-03", "Voices/01_Infected/brood/ambient-04", "Voices/01_Infected/brood/ambient-05"}},
            {"brood/attack",new string[]{"Voices/01_Infected/brood/attack-00", "Voices/01_Infected/brood/attack-01", "Voices/01_Infected/brood/attack-02", "Voices/01_Infected/brood/attack-03"}},
            {"brood/dead",new string[]{"Voices/01_Infected/brood/dead-00", "Voices/01_Infected/brood/dead-01", "Voices/01_Infected/brood/dead-02"}},
            {"brood/hit",new string[]{"Voices/01_Infected/brood/hit-00", "Voices/01_Infected/brood/hit-01", "Voices/01_Infected/brood/hit-02", "Voices/01_Infected/brood/hit-03"}},
            {"brute/ability_heavy_swing",new string[]{"Voices/01_Infected/brute/ability_heavy_swing-00", "Voices/01_Infected/brute/ability_heavy_swing-01", "Voices/01_Infected/brute/ability_heavy_swing-02"}},
            {"brute/ambient",new string[]{"Voices/01_Infected/brute/ambient-00", "Voices/01_Infected/brute/ambient-01", "Voices/01_Infected/brute/ambient-02", "Voices/01_Infected/brute/ambient-03", "Voices/01_Infected/brute/ambient-04", "Voices/01_Infected/brute/ambient-05"}},
            {"brute/attack",new string[]{"Voices/01_Infected/brute/attack-00", "Voices/01_Infected/brute/attack-01", "Voices/01_Infected/brute/attack-02", "Voices/01_Infected/brute/attack-03"}},
            {"brute/dead",new string[]{"Voices/01_Infected/brute/dead-00", "Voices/01_Infected/brute/dead-01", "Voices/01_Infected/brute/dead-02"}},
            {"brute/hit",new string[]{"Voices/01_Infected/brute/hit-00", "Voices/01_Infected/brute/hit-01", "Voices/01_Infected/brute/hit-02", "Voices/01_Infected/brute/hit-03"}},
            {"drummer/ability_slam",new string[]{"Voices/01_Infected/drummer/ability_slam-00", "Voices/01_Infected/drummer/ability_slam-01", "Voices/01_Infected/drummer/ability_slam-02"}},
            {"drummer/ambient",new string[]{"Voices/01_Infected/drummer/ambient-00", "Voices/01_Infected/drummer/ambient-01", "Voices/01_Infected/drummer/ambient-02", "Voices/01_Infected/drummer/ambient-03", "Voices/01_Infected/drummer/ambient-04", "Voices/01_Infected/drummer/ambient-05"}},
            {"drummer/attack",new string[]{"Voices/01_Infected/drummer/attack-00", "Voices/01_Infected/drummer/attack-01", "Voices/01_Infected/drummer/attack-02", "Voices/01_Infected/drummer/attack-03"}},
            {"drummer/dead",new string[]{"Voices/01_Infected/drummer/dead-00", "Voices/01_Infected/drummer/dead-01", "Voices/01_Infected/drummer/dead-02"}},
            {"drummer/hit",new string[]{"Voices/01_Infected/drummer/hit-00", "Voices/01_Infected/drummer/hit-01", "Voices/01_Infected/drummer/hit-02", "Voices/01_Infected/drummer/hit-03"}},
            {"drummer-piston/ability_pulse",new string[]{"Voices/01_Infected/drummer-piston/ability_pulse-00", "Voices/01_Infected/drummer-piston/ability_pulse-01", "Voices/01_Infected/drummer-piston/ability_pulse-02"}},
            {"drummer-piston/ambient",new string[]{"Voices/01_Infected/drummer-piston/ambient-00", "Voices/01_Infected/drummer-piston/ambient-01", "Voices/01_Infected/drummer-piston/ambient-02", "Voices/01_Infected/drummer-piston/ambient-03", "Voices/01_Infected/drummer-piston/ambient-04", "Voices/01_Infected/drummer-piston/ambient-05"}},
            {"drummer-piston/attack",new string[]{"Voices/01_Infected/drummer-piston/attack-00", "Voices/01_Infected/drummer-piston/attack-01", "Voices/01_Infected/drummer-piston/attack-02", "Voices/01_Infected/drummer-piston/attack-03"}},
            {"drummer-piston/dead",new string[]{"Voices/01_Infected/drummer-piston/dead-00", "Voices/01_Infected/drummer-piston/dead-01", "Voices/01_Infected/drummer-piston/dead-02"}},
            {"drummer-piston/hit",new string[]{"Voices/01_Infected/drummer-piston/hit-00", "Voices/01_Infected/drummer-piston/hit-01", "Voices/01_Infected/drummer-piston/hit-02", "Voices/01_Infected/drummer-piston/hit-03"}},
            {"grunt/ability_alert",new string[]{"Voices/01_Infected/grunt/ability_alert-00", "Voices/01_Infected/grunt/ability_alert-01", "Voices/01_Infected/grunt/ability_alert-02"}},
            {"grunt/ambient",new string[]{"Voices/01_Infected/grunt/ambient-00", "Voices/01_Infected/grunt/ambient-01", "Voices/01_Infected/grunt/ambient-02", "Voices/01_Infected/grunt/ambient-03", "Voices/01_Infected/grunt/ambient-04", "Voices/01_Infected/grunt/ambient-05"}},
            {"grunt/attack",new string[]{"Voices/01_Infected/grunt/attack-00", "Voices/01_Infected/grunt/attack-01", "Voices/01_Infected/grunt/attack-02", "Voices/01_Infected/grunt/attack-03"}},
            {"grunt/dead",new string[]{"Voices/01_Infected/grunt/dead-00", "Voices/01_Infected/grunt/dead-01", "Voices/01_Infected/grunt/dead-02"}},
            {"grunt/hit",new string[]{"Voices/01_Infected/grunt/hit-00", "Voices/01_Infected/grunt/hit-01", "Voices/01_Infected/grunt/hit-02", "Voices/01_Infected/grunt/hit-03"}},
            {"healer/ability_spray",new string[]{"Voices/01_Infected/healer/ability_spray-00", "Voices/01_Infected/healer/ability_spray-01", "Voices/01_Infected/healer/ability_spray-02"}},
            {"healer/ambient",new string[]{"Voices/01_Infected/healer/ambient-00", "Voices/01_Infected/healer/ambient-01", "Voices/01_Infected/healer/ambient-02", "Voices/01_Infected/healer/ambient-03", "Voices/01_Infected/healer/ambient-04", "Voices/01_Infected/healer/ambient-05"}},
            {"healer/attack",new string[]{"Voices/01_Infected/healer/attack-00", "Voices/01_Infected/healer/attack-01", "Voices/01_Infected/healer/attack-02", "Voices/01_Infected/healer/attack-03"}},
            {"healer/dead",new string[]{"Voices/01_Infected/healer/dead-00", "Voices/01_Infected/healer/dead-01", "Voices/01_Infected/healer/dead-02"}},
            {"healer/hit",new string[]{"Voices/01_Infected/healer/hit-00", "Voices/01_Infected/healer/hit-01", "Voices/01_Infected/healer/hit-02", "Voices/01_Infected/healer/hit-03"}},
            {"healer-beam/ability_beam",new string[]{"Voices/01_Infected/healer-beam/ability_beam-00", "Voices/01_Infected/healer-beam/ability_beam-01", "Voices/01_Infected/healer-beam/ability_beam-02"}},
            {"healer-beam/ambient",new string[]{"Voices/01_Infected/healer-beam/ambient-00", "Voices/01_Infected/healer-beam/ambient-01", "Voices/01_Infected/healer-beam/ambient-02", "Voices/01_Infected/healer-beam/ambient-03", "Voices/01_Infected/healer-beam/ambient-04", "Voices/01_Infected/healer-beam/ambient-05"}},
            {"healer-beam/attack",new string[]{"Voices/01_Infected/healer-beam/attack-00", "Voices/01_Infected/healer-beam/attack-01", "Voices/01_Infected/healer-beam/attack-02", "Voices/01_Infected/healer-beam/attack-03"}},
            {"healer-beam/dead",new string[]{"Voices/01_Infected/healer-beam/dead-00", "Voices/01_Infected/healer-beam/dead-01", "Voices/01_Infected/healer-beam/dead-02"}},
            {"healer-beam/hit",new string[]{"Voices/01_Infected/healer-beam/hit-00", "Voices/01_Infected/healer-beam/hit-01", "Voices/01_Infected/healer-beam/hit-02", "Voices/01_Infected/healer-beam/hit-03"}},
            {"healer-bug/ability_cloud",new string[]{"Voices/01_Infected/healer-bug/ability_cloud-00", "Voices/01_Infected/healer-bug/ability_cloud-01", "Voices/01_Infected/healer-bug/ability_cloud-02"}},
            {"healer-bug/ability_heal",new string[]{"Voices/01_Infected/healer-bug/ability_heal-00", "Voices/01_Infected/healer-bug/ability_heal-01", "Voices/01_Infected/healer-bug/ability_heal-02"}},
            {"healer-bug/ambient",new string[]{"Voices/01_Infected/healer-bug/ambient-00", "Voices/01_Infected/healer-bug/ambient-01", "Voices/01_Infected/healer-bug/ambient-02", "Voices/01_Infected/healer-bug/ambient-03", "Voices/01_Infected/healer-bug/ambient-04", "Voices/01_Infected/healer-bug/ambient-05"}},
            {"healer-bug/attack",new string[]{"Voices/01_Infected/healer-bug/attack-00", "Voices/01_Infected/healer-bug/attack-01", "Voices/01_Infected/healer-bug/attack-02", "Voices/01_Infected/healer-bug/attack-03"}},
            {"healer-bug/dead",new string[]{"Voices/01_Infected/healer-bug/dead-00", "Voices/01_Infected/healer-bug/dead-01", "Voices/01_Infected/healer-bug/dead-02"}},
            {"healer-bug/hit",new string[]{"Voices/01_Infected/healer-bug/hit-00", "Voices/01_Infected/healer-bug/hit-01", "Voices/01_Infected/healer-bug/hit-02", "Voices/01_Infected/healer-bug/hit-03"}},
            {"hook/ability_cast",new string[]{"Voices/01_Infected/hook/ability_cast-00", "Voices/01_Infected/hook/ability_cast-01", "Voices/01_Infected/hook/ability_cast-02"}},
            {"hook/ability_chain_break",new string[]{"Voices/01_Infected/hook/ability_chain_break-00", "Voices/01_Infected/hook/ability_chain_break-01", "Voices/01_Infected/hook/ability_chain_break-02"}},
            {"hook/ability_pull",new string[]{"Voices/01_Infected/hook/ability_pull-00", "Voices/01_Infected/hook/ability_pull-01", "Voices/01_Infected/hook/ability_pull-02"}},
            {"hook/ambient",new string[]{"Voices/01_Infected/hook/ambient-00", "Voices/01_Infected/hook/ambient-01", "Voices/01_Infected/hook/ambient-02", "Voices/01_Infected/hook/ambient-03", "Voices/01_Infected/hook/ambient-04", "Voices/01_Infected/hook/ambient-05"}},
            {"hook/attack",new string[]{"Voices/01_Infected/hook/attack-00", "Voices/01_Infected/hook/attack-01", "Voices/01_Infected/hook/attack-02", "Voices/01_Infected/hook/attack-03"}},
            {"hook/dead",new string[]{"Voices/01_Infected/hook/dead-00", "Voices/01_Infected/hook/dead-01", "Voices/01_Infected/hook/dead-02"}},
            {"hook/hit",new string[]{"Voices/01_Infected/hook/hit-00", "Voices/01_Infected/hook/hit-01", "Voices/01_Infected/hook/hit-02", "Voices/01_Infected/hook/hit-03"}},
            {"mimic/ability_reveal",new string[]{"Voices/01_Infected/mimic/ability_reveal-00", "Voices/01_Infected/mimic/ability_reveal-01", "Voices/01_Infected/mimic/ability_reveal-02"}},
            {"mimic/ability_snap",new string[]{"Voices/01_Infected/mimic/ability_snap-00", "Voices/01_Infected/mimic/ability_snap-01", "Voices/01_Infected/mimic/ability_snap-02"}},
            {"mimic/ambient",new string[]{"Voices/01_Infected/mimic/ambient-00", "Voices/01_Infected/mimic/ambient-01", "Voices/01_Infected/mimic/ambient-02", "Voices/01_Infected/mimic/ambient-03", "Voices/01_Infected/mimic/ambient-04", "Voices/01_Infected/mimic/ambient-05"}},
            {"mimic/attack",new string[]{"Voices/01_Infected/mimic/attack-00", "Voices/01_Infected/mimic/attack-01", "Voices/01_Infected/mimic/attack-02", "Voices/01_Infected/mimic/attack-03"}},
            {"mimic/dead",new string[]{"Voices/01_Infected/mimic/dead-00", "Voices/01_Infected/mimic/dead-01", "Voices/01_Infected/mimic/dead-02"}},
            {"mimic/hit",new string[]{"Voices/01_Infected/mimic/hit-00", "Voices/01_Infected/mimic/hit-01", "Voices/01_Infected/mimic/hit-02", "Voices/01_Infected/mimic/hit-03"}},
            {"mimic-armor/ability_reveal",new string[]{"Voices/01_Infected/mimic-armor/ability_reveal-00", "Voices/01_Infected/mimic-armor/ability_reveal-01", "Voices/01_Infected/mimic-armor/ability_reveal-02"}},
            {"mimic-armor/ability_snap",new string[]{"Voices/01_Infected/mimic-armor/ability_snap-00", "Voices/01_Infected/mimic-armor/ability_snap-01", "Voices/01_Infected/mimic-armor/ability_snap-02"}},
            {"mimic-armor/ambient",new string[]{"Voices/01_Infected/mimic-armor/ambient-00", "Voices/01_Infected/mimic-armor/ambient-01", "Voices/01_Infected/mimic-armor/ambient-02", "Voices/01_Infected/mimic-armor/ambient-03", "Voices/01_Infected/mimic-armor/ambient-04", "Voices/01_Infected/mimic-armor/ambient-05"}},
            {"mimic-armor/attack",new string[]{"Voices/01_Infected/mimic-armor/attack-00", "Voices/01_Infected/mimic-armor/attack-01", "Voices/01_Infected/mimic-armor/attack-02", "Voices/01_Infected/mimic-armor/attack-03"}},
            {"mimic-armor/dead",new string[]{"Voices/01_Infected/mimic-armor/dead-00", "Voices/01_Infected/mimic-armor/dead-01", "Voices/01_Infected/mimic-armor/dead-02"}},
            {"mimic-armor/hit",new string[]{"Voices/01_Infected/mimic-armor/hit-00", "Voices/01_Infected/mimic-armor/hit-01", "Voices/01_Infected/mimic-armor/hit-02", "Voices/01_Infected/mimic-armor/hit-03"}},
            {"runner/ability_sprint",new string[]{"Voices/01_Infected/runner/ability_sprint-00", "Voices/01_Infected/runner/ability_sprint-01", "Voices/01_Infected/runner/ability_sprint-02"}},
            {"runner/ambient",new string[]{"Voices/01_Infected/runner/ambient-00", "Voices/01_Infected/runner/ambient-01", "Voices/01_Infected/runner/ambient-02", "Voices/01_Infected/runner/ambient-03", "Voices/01_Infected/runner/ambient-04", "Voices/01_Infected/runner/ambient-05"}},
            {"runner/attack",new string[]{"Voices/01_Infected/runner/attack-00", "Voices/01_Infected/runner/attack-01", "Voices/01_Infected/runner/attack-02", "Voices/01_Infected/runner/attack-03"}},
            {"runner/dead",new string[]{"Voices/01_Infected/runner/dead-00", "Voices/01_Infected/runner/dead-01", "Voices/01_Infected/runner/dead-02"}},
            {"runner/hit",new string[]{"Voices/01_Infected/runner/hit-00", "Voices/01_Infected/runner/hit-01", "Voices/01_Infected/runner/hit-02", "Voices/01_Infected/runner/hit-03"}},
            {"screecher/ability_cone",new string[]{"Voices/01_Infected/screecher/ability_cone-00", "Voices/01_Infected/screecher/ability_cone-01", "Voices/01_Infected/screecher/ability_cone-02"}},
            {"screecher/ambient",new string[]{"Voices/01_Infected/screecher/ambient-00", "Voices/01_Infected/screecher/ambient-01", "Voices/01_Infected/screecher/ambient-02", "Voices/01_Infected/screecher/ambient-03", "Voices/01_Infected/screecher/ambient-04", "Voices/01_Infected/screecher/ambient-05"}},
            {"screecher/attack",new string[]{"Voices/01_Infected/screecher/attack-00", "Voices/01_Infected/screecher/attack-01", "Voices/01_Infected/screecher/attack-02", "Voices/01_Infected/screecher/attack-03"}},
            {"screecher/dead",new string[]{"Voices/01_Infected/screecher/dead-00", "Voices/01_Infected/screecher/dead-01", "Voices/01_Infected/screecher/dead-02"}},
            {"screecher/hit",new string[]{"Voices/01_Infected/screecher/hit-00", "Voices/01_Infected/screecher/hit-01", "Voices/01_Infected/screecher/hit-02", "Voices/01_Infected/screecher/hit-03"}},
            {"screecher-support/ability_buff",new string[]{"Voices/01_Infected/screecher-support/ability_buff-00", "Voices/01_Infected/screecher-support/ability_buff-01", "Voices/01_Infected/screecher-support/ability_buff-02"}},
            {"screecher-support/ambient",new string[]{"Voices/01_Infected/screecher-support/ambient-00", "Voices/01_Infected/screecher-support/ambient-01", "Voices/01_Infected/screecher-support/ambient-02", "Voices/01_Infected/screecher-support/ambient-03", "Voices/01_Infected/screecher-support/ambient-04", "Voices/01_Infected/screecher-support/ambient-05"}},
            {"screecher-support/attack",new string[]{"Voices/01_Infected/screecher-support/attack-00", "Voices/01_Infected/screecher-support/attack-01", "Voices/01_Infected/screecher-support/attack-02", "Voices/01_Infected/screecher-support/attack-03"}},
            {"screecher-support/dead",new string[]{"Voices/01_Infected/screecher-support/dead-00", "Voices/01_Infected/screecher-support/dead-01", "Voices/01_Infected/screecher-support/dead-02"}},
            {"screecher-support/hit",new string[]{"Voices/01_Infected/screecher-support/hit-00", "Voices/01_Infected/screecher-support/hit-01", "Voices/01_Infected/screecher-support/hit-02", "Voices/01_Infected/screecher-support/hit-03"}},
            {"shield/ability_guard",new string[]{"Voices/01_Infected/shield/ability_guard-00", "Voices/01_Infected/shield/ability_guard-01", "Voices/01_Infected/shield/ability_guard-02"}},
            {"shield/ability_shield_break",new string[]{"Voices/01_Infected/shield/ability_shield_break-00", "Voices/01_Infected/shield/ability_shield_break-01", "Voices/01_Infected/shield/ability_shield_break-02"}},
            {"shield/ambient",new string[]{"Voices/01_Infected/shield/ambient-00", "Voices/01_Infected/shield/ambient-01", "Voices/01_Infected/shield/ambient-02", "Voices/01_Infected/shield/ambient-03", "Voices/01_Infected/shield/ambient-04", "Voices/01_Infected/shield/ambient-05"}},
            {"shield/attack",new string[]{"Voices/01_Infected/shield/attack-00", "Voices/01_Infected/shield/attack-01", "Voices/01_Infected/shield/attack-02", "Voices/01_Infected/shield/attack-03"}},
            {"shield/dead",new string[]{"Voices/01_Infected/shield/dead-00", "Voices/01_Infected/shield/dead-01", "Voices/01_Infected/shield/dead-02"}},
            {"shield/hit",new string[]{"Voices/01_Infected/shield/hit-00", "Voices/01_Infected/shield/hit-01", "Voices/01_Infected/shield/hit-02", "Voices/01_Infected/shield/hit-03"}},
            {"shield-heavy/ability_brace",new string[]{"Voices/01_Infected/shield-heavy/ability_brace-00", "Voices/01_Infected/shield-heavy/ability_brace-01", "Voices/01_Infected/shield-heavy/ability_brace-02"}},
            {"shield-heavy/ability_head_block",new string[]{"Voices/01_Infected/shield-heavy/ability_head_block-00", "Voices/01_Infected/shield-heavy/ability_head_block-01", "Voices/01_Infected/shield-heavy/ability_head_block-02"}},
            {"shield-heavy/ambient",new string[]{"Voices/01_Infected/shield-heavy/ambient-00", "Voices/01_Infected/shield-heavy/ambient-01", "Voices/01_Infected/shield-heavy/ambient-02", "Voices/01_Infected/shield-heavy/ambient-03", "Voices/01_Infected/shield-heavy/ambient-04", "Voices/01_Infected/shield-heavy/ambient-05"}},
            {"shield-heavy/attack",new string[]{"Voices/01_Infected/shield-heavy/attack-00", "Voices/01_Infected/shield-heavy/attack-01", "Voices/01_Infected/shield-heavy/attack-02", "Voices/01_Infected/shield-heavy/attack-03"}},
            {"shield-heavy/dead",new string[]{"Voices/01_Infected/shield-heavy/dead-00", "Voices/01_Infected/shield-heavy/dead-01", "Voices/01_Infected/shield-heavy/dead-02"}},
            {"shield-heavy/hit",new string[]{"Voices/01_Infected/shield-heavy/hit-00", "Voices/01_Infected/shield-heavy/hit-01", "Voices/01_Infected/shield-heavy/hit-02", "Voices/01_Infected/shield-heavy/hit-03"}},
            {"spitter/ability_spit",new string[]{"Voices/01_Infected/spitter/ability_spit-00", "Voices/01_Infected/spitter/ability_spit-01", "Voices/01_Infected/spitter/ability_spit-02"}},
            {"spitter/ambient",new string[]{"Voices/01_Infected/spitter/ambient-00", "Voices/01_Infected/spitter/ambient-01", "Voices/01_Infected/spitter/ambient-02", "Voices/01_Infected/spitter/ambient-03", "Voices/01_Infected/spitter/ambient-04", "Voices/01_Infected/spitter/ambient-05"}},
            {"spitter/attack",new string[]{"Voices/01_Infected/spitter/attack-00", "Voices/01_Infected/spitter/attack-01", "Voices/01_Infected/spitter/attack-02", "Voices/01_Infected/spitter/attack-03"}},
            {"spitter/dead",new string[]{"Voices/01_Infected/spitter/dead-00", "Voices/01_Infected/spitter/dead-01", "Voices/01_Infected/spitter/dead-02"}},
            {"spitter/hit",new string[]{"Voices/01_Infected/spitter/hit-00", "Voices/01_Infected/spitter/hit-01", "Voices/01_Infected/spitter/hit-02", "Voices/01_Infected/spitter/hit-03"}},
            {"stalker/ability_leap",new string[]{"Voices/01_Infected/stalker/ability_leap-00", "Voices/01_Infected/stalker/ability_leap-01", "Voices/01_Infected/stalker/ability_leap-02"}},
            {"stalker/ability_reveal",new string[]{"Voices/01_Infected/stalker/ability_reveal-00", "Voices/01_Infected/stalker/ability_reveal-01", "Voices/01_Infected/stalker/ability_reveal-02"}},
            {"stalker/ambient",new string[]{"Voices/01_Infected/stalker/ambient-00", "Voices/01_Infected/stalker/ambient-01", "Voices/01_Infected/stalker/ambient-02", "Voices/01_Infected/stalker/ambient-03", "Voices/01_Infected/stalker/ambient-04", "Voices/01_Infected/stalker/ambient-05"}},
            {"stalker/attack",new string[]{"Voices/01_Infected/stalker/attack-00", "Voices/01_Infected/stalker/attack-01", "Voices/01_Infected/stalker/attack-02", "Voices/01_Infected/stalker/attack-03"}},
            {"stalker/dead",new string[]{"Voices/01_Infected/stalker/dead-00", "Voices/01_Infected/stalker/dead-01", "Voices/01_Infected/stalker/dead-02"}},
            {"stalker/hit",new string[]{"Voices/01_Infected/stalker/hit-00", "Voices/01_Infected/stalker/hit-01", "Voices/01_Infected/stalker/hit-02", "Voices/01_Infected/stalker/hit-03"}},
            {"armor/ability_charge",new string[]{"Voices/02_Bosses/armor/ability_charge-00", "Voices/02_Bosses/armor/ability_charge-01", "Voices/02_Bosses/armor/ability_charge-02"}},
            {"armor/ability_phase2",new string[]{"Voices/02_Bosses/armor/ability_phase2-00", "Voices/02_Bosses/armor/ability_phase2-01", "Voices/02_Bosses/armor/ability_phase2-02"}},
            {"armor/ability_slam",new string[]{"Voices/02_Bosses/armor/ability_slam-00", "Voices/02_Bosses/armor/ability_slam-01", "Voices/02_Bosses/armor/ability_slam-02"}},
            {"armor/ambient",new string[]{"Voices/02_Bosses/armor/ambient-00", "Voices/02_Bosses/armor/ambient-01", "Voices/02_Bosses/armor/ambient-02", "Voices/02_Bosses/armor/ambient-03", "Voices/02_Bosses/armor/ambient-04", "Voices/02_Bosses/armor/ambient-05"}},
            {"armor/attack",new string[]{"Voices/02_Bosses/armor/attack-00", "Voices/02_Bosses/armor/attack-01", "Voices/02_Bosses/armor/attack-02", "Voices/02_Bosses/armor/attack-03"}},
            {"armor/dead",new string[]{"Voices/02_Bosses/armor/dead-00", "Voices/02_Bosses/armor/dead-01", "Voices/02_Bosses/armor/dead-02"}},
            {"armor/hit",new string[]{"Voices/02_Bosses/armor/hit-00", "Voices/02_Bosses/armor/hit-01", "Voices/02_Bosses/armor/hit-02", "Voices/02_Bosses/armor/hit-03"}},
            {"crusher/ability_deploy",new string[]{"Voices/02_Bosses/crusher/ability_deploy-00", "Voices/02_Bosses/crusher/ability_deploy-01", "Voices/02_Bosses/crusher/ability_deploy-02"}},
            {"crusher/ability_phase2",new string[]{"Voices/02_Bosses/crusher/ability_phase2-00", "Voices/02_Bosses/crusher/ability_phase2-01", "Voices/02_Bosses/crusher/ability_phase2-02"}},
            {"crusher/ability_shield_down",new string[]{"Voices/02_Bosses/crusher/ability_shield_down-00", "Voices/02_Bosses/crusher/ability_shield_down-01", "Voices/02_Bosses/crusher/ability_shield_down-02"}},
            {"crusher/ambient",new string[]{"Voices/02_Bosses/crusher/ambient-00", "Voices/02_Bosses/crusher/ambient-01", "Voices/02_Bosses/crusher/ambient-02", "Voices/02_Bosses/crusher/ambient-03", "Voices/02_Bosses/crusher/ambient-04", "Voices/02_Bosses/crusher/ambient-05"}},
            {"crusher/attack",new string[]{"Voices/02_Bosses/crusher/attack-00", "Voices/02_Bosses/crusher/attack-01", "Voices/02_Bosses/crusher/attack-02", "Voices/02_Bosses/crusher/attack-03"}},
            {"crusher/dead",new string[]{"Voices/02_Bosses/crusher/dead-00", "Voices/02_Bosses/crusher/dead-01", "Voices/02_Bosses/crusher/dead-02"}},
            {"crusher/hit",new string[]{"Voices/02_Bosses/crusher/hit-00", "Voices/02_Bosses/crusher/hit-01", "Voices/02_Bosses/crusher/hit-02", "Voices/02_Bosses/crusher/hit-03"}},
            {"oracle/ability_dual_field",new string[]{"Voices/02_Bosses/oracle/ability_dual_field-00", "Voices/02_Bosses/oracle/ability_dual_field-01", "Voices/02_Bosses/oracle/ability_dual_field-02"}},
            {"oracle/ability_phase2",new string[]{"Voices/02_Bosses/oracle/ability_phase2-00", "Voices/02_Bosses/oracle/ability_phase2-01", "Voices/02_Bosses/oracle/ability_phase2-02"}},
            {"oracle/ability_pull",new string[]{"Voices/02_Bosses/oracle/ability_pull-00", "Voices/02_Bosses/oracle/ability_pull-01", "Voices/02_Bosses/oracle/ability_pull-02"}},
            {"oracle/ability_push",new string[]{"Voices/02_Bosses/oracle/ability_push-00", "Voices/02_Bosses/oracle/ability_push-01", "Voices/02_Bosses/oracle/ability_push-02"}},
            {"oracle/ambient",new string[]{"Voices/02_Bosses/oracle/ambient-00", "Voices/02_Bosses/oracle/ambient-01", "Voices/02_Bosses/oracle/ambient-02", "Voices/02_Bosses/oracle/ambient-03", "Voices/02_Bosses/oracle/ambient-04", "Voices/02_Bosses/oracle/ambient-05"}},
            {"oracle/attack",new string[]{"Voices/02_Bosses/oracle/attack-00", "Voices/02_Bosses/oracle/attack-01", "Voices/02_Bosses/oracle/attack-02", "Voices/02_Bosses/oracle/attack-03"}},
            {"oracle/dead",new string[]{"Voices/02_Bosses/oracle/dead-00", "Voices/02_Bosses/oracle/dead-01", "Voices/02_Bosses/oracle/dead-02"}},
            {"oracle/hit",new string[]{"Voices/02_Bosses/oracle/hit-00", "Voices/02_Bosses/oracle/hit-01", "Voices/02_Bosses/oracle/hit-02", "Voices/02_Bosses/oracle/hit-03"}},
            {"phantom/ability_hatch",new string[]{"Voices/02_Bosses/phantom/ability_hatch-00", "Voices/02_Bosses/phantom/ability_hatch-01", "Voices/02_Bosses/phantom/ability_hatch-02"}},
            {"phantom/ability_lay",new string[]{"Voices/02_Bosses/phantom/ability_lay-00", "Voices/02_Bosses/phantom/ability_lay-01", "Voices/02_Bosses/phantom/ability_lay-02"}},
            {"phantom/ability_phase2",new string[]{"Voices/02_Bosses/phantom/ability_phase2-00", "Voices/02_Bosses/phantom/ability_phase2-01", "Voices/02_Bosses/phantom/ability_phase2-02"}},
            {"phantom/ambient",new string[]{"Voices/02_Bosses/phantom/ambient-00", "Voices/02_Bosses/phantom/ambient-01", "Voices/02_Bosses/phantom/ambient-02", "Voices/02_Bosses/phantom/ambient-03", "Voices/02_Bosses/phantom/ambient-04", "Voices/02_Bosses/phantom/ambient-05"}},
            {"phantom/attack",new string[]{"Voices/02_Bosses/phantom/attack-00", "Voices/02_Bosses/phantom/attack-01", "Voices/02_Bosses/phantom/attack-02", "Voices/02_Bosses/phantom/attack-03"}},
            {"phantom/dead",new string[]{"Voices/02_Bosses/phantom/dead-00", "Voices/02_Bosses/phantom/dead-01", "Voices/02_Bosses/phantom/dead-02"}},
            {"phantom/hit",new string[]{"Voices/02_Bosses/phantom/hit-00", "Voices/02_Bosses/phantom/hit-01", "Voices/02_Bosses/phantom/hit-02", "Voices/02_Bosses/phantom/hit-03"}},
            {"titan/ability_cast",new string[]{"Voices/02_Bosses/titan/ability_cast-00", "Voices/02_Bosses/titan/ability_cast-01", "Voices/02_Bosses/titan/ability_cast-02"}},
            {"titan/ability_core_open",new string[]{"Voices/02_Bosses/titan/ability_core_open-00", "Voices/02_Bosses/titan/ability_core_open-01", "Voices/02_Bosses/titan/ability_core_open-02"}},
            {"titan/ability_multi_cast",new string[]{"Voices/02_Bosses/titan/ability_multi_cast-00", "Voices/02_Bosses/titan/ability_multi_cast-01", "Voices/02_Bosses/titan/ability_multi_cast-02"}},
            {"titan/ability_phase2",new string[]{"Voices/02_Bosses/titan/ability_phase2-00", "Voices/02_Bosses/titan/ability_phase2-01", "Voices/02_Bosses/titan/ability_phase2-02"}},
            {"titan/ambient",new string[]{"Voices/02_Bosses/titan/ambient-00", "Voices/02_Bosses/titan/ambient-01", "Voices/02_Bosses/titan/ambient-02", "Voices/02_Bosses/titan/ambient-03", "Voices/02_Bosses/titan/ambient-04", "Voices/02_Bosses/titan/ambient-05"}},
            {"titan/attack",new string[]{"Voices/02_Bosses/titan/attack-00", "Voices/02_Bosses/titan/attack-01", "Voices/02_Bosses/titan/attack-02", "Voices/02_Bosses/titan/attack-03"}},
            {"titan/dead",new string[]{"Voices/02_Bosses/titan/dead-00", "Voices/02_Bosses/titan/dead-01", "Voices/02_Bosses/titan/dead-02"}},
            {"titan/hit",new string[]{"Voices/02_Bosses/titan/hit-00", "Voices/02_Bosses/titan/hit-01", "Voices/02_Bosses/titan/hit-02", "Voices/02_Bosses/titan/hit-03"}},
            {"venom/ability_phase2",new string[]{"Voices/02_Bosses/venom/ability_phase2-00", "Voices/02_Bosses/venom/ability_phase2-01", "Voices/02_Bosses/venom/ability_phase2-02"}},
            {"venom/ability_spray",new string[]{"Voices/02_Bosses/venom/ability_spray-00", "Voices/02_Bosses/venom/ability_spray-01", "Voices/02_Bosses/venom/ability_spray-02"}},
            {"venom/ability_vapor_death",new string[]{"Voices/02_Bosses/venom/ability_vapor_death-00", "Voices/02_Bosses/venom/ability_vapor_death-01", "Voices/02_Bosses/venom/ability_vapor_death-02"}},
            {"venom/ability_volley",new string[]{"Voices/02_Bosses/venom/ability_volley-00", "Voices/02_Bosses/venom/ability_volley-01", "Voices/02_Bosses/venom/ability_volley-02"}},
            {"venom/ambient",new string[]{"Voices/02_Bosses/venom/ambient-00", "Voices/02_Bosses/venom/ambient-01", "Voices/02_Bosses/venom/ambient-02", "Voices/02_Bosses/venom/ambient-03", "Voices/02_Bosses/venom/ambient-04", "Voices/02_Bosses/venom/ambient-05"}},
            {"venom/attack",new string[]{"Voices/02_Bosses/venom/attack-00", "Voices/02_Bosses/venom/attack-01", "Voices/02_Bosses/venom/attack-02", "Voices/02_Bosses/venom/attack-03"}},
            {"venom/dead",new string[]{"Voices/02_Bosses/venom/dead-00", "Voices/02_Bosses/venom/dead-01", "Voices/02_Bosses/venom/dead-02"}},
            {"venom/hit",new string[]{"Voices/02_Bosses/venom/hit-00", "Voices/02_Bosses/venom/hit-01", "Voices/02_Bosses/venom/hit-02", "Voices/02_Bosses/venom/hit-03"}},
        };
        static readonly Dictionary<string,AudioClip> cache=new Dictionary<string,AudioClip>();
        static readonly Dictionary<string,int> last=new Dictionary<string,int>();
        static readonly System.Random rng=new System.Random();
        static CrestSoundBank bank;
        class Slot {
            public AudioSource src;
            public string key;
            public float start,end;
            public Transform follow;
            public bool flame;
        }
        readonly List<Slot> slots=new List<Slot>();
        static AudioClip Pick(string key){
            if(!paths.TryGetValue(key,out var files))return null;
            int n=rng.Next(files.Length);
            if(files.Length>1 && last.TryGetValue(key,out int prev) && prev==n)n=(n+1+rng.Next(files.Length-1))%files.Length;
            last[key]=n;
            var path=files[n];
            if(!cache.TryGetValue(path,out var clip))cache[path]=clip=Resources.Load<AudioClip>(Root+path);
            return clip;
        }
        public static bool Play(string key,Vector3 pos,float gain=.32f,bool local=false,int cap=4,float life=0,Transform follow=null){
            if(!bank){
                var root=new GameObject("Sector Crest SFX");
                if(CrestSession.Instance)root.transform.SetParent(CrestSession.Instance.transform,false);
                bank=root.AddComponent<CrestSoundBank>();
            }
            float now=Time.time;
            Slot free=null,quiet=null;int count=0;
            foreach(var s in bank.slots){
                if(!s.src.isPlaying){free=s;continue;}
                if(!s.src.loop && (quiet==null || s.src.volume<quiet.src.volume))quiet=s;
                if(s.key!=key)continue;
                if(s.flame && s.follow==follow){s.end=now+life;return true;}
                if((key=="acid_spit" || key=="acid_splash") && now-s.start<.09f && (s.src.transform.position-pos).sqrMagnitude<5)return true;
                if(++count>=cap)return true;
            }
            var clip=Pick(key);
            if(!clip)return false;
            if(free==null){
                if(bank.slots.Count>=36){
                    if(quiet==null || (!local && quiet.src.volume>=gain))return true;
                    free=quiet;
                }else{
                    var go=new GameObject("Voice");go.transform.SetParent(bank.transform);
                    free=new Slot{src=go.AddComponent<AudioSource>()};bank.slots.Add(free);
                }
            }
            var a=free.src;a.Stop();a.playOnAwake=false;a.clip=clip;a.loop=life>0;
            a.volume=gain;a.spatialBlend=local?0:1;a.dopplerLevel=0;a.minDistance=2.8f;a.maxDistance=36;
            a.rolloffMode=AudioRolloffMode.Logarithmic;a.transform.position=pos;
            free.key=key;free.start=now;free.follow=follow;free.end=now+life;free.flame=key=="peklo_loop";
            a.Play();
            if(free.flame)Play("peklo_start",pos,.32f,local);
            return true;
        }
        void Update(){
            for(int i=slots.Count-1;i>=0;i--){
                var s=slots[i];var a=s.src;
                if(s.follow)a.transform.position=s.follow.position;
                if(!a.loop || !a.isPlaying)continue;
                if(Time.time<s.end && (!s.flame || s.follow))continue;
                a.Stop();a.loop=false;
                if(s.flame)Play("peklo_stop",a.transform.position,.28f,a.spatialBlend==0);
            }
        }
        public static void Fx(int k,Vector3 a,Vector3 b,int c,float duration){
            if(k==4 && c==0x9dff21)Play("acid_puddle_loop",a,.105f,false,3,duration);
            if(k==65)Play("acid_spit",a);
            if(k==66)Play("acid_splash",a,.23f);
            if(k==170)Play(c==0xffa65e && duration<.27f?"drummer-piston/ability_pulse":"seismic_wave",a,.34f);
            if(k==171)Play("screecher_buff",a,.42f);
            if(k==172)Play("screecher_damage",a,.46f);
            if(k==0 && c==0x66ccff)Play("grozovoy-kontur_chain",b,.16f,false,2);
            if(k==3 && c==0x69caff)Play("ground_slam_mob",a);
        }
#if UNITY_EDITOR
        [UnityEditor.MenuItem("Tools/Sector Crest/Audio - Verify SCBank")]
        static void Verify(){
            int ok=0,bad=0;
            foreach(var group in paths.Values)foreach(var file in group){
                var clip=Resources.Load<AudioClip>(Root+file);
                if(clip && clip.samples>0 && clip.channels==1 && clip.frequency==48000)ok++;
                else if(++bad<=8)Debug.LogError("Check file or import settings: "+Root+file+".wav");
            }
            cache.Clear();
            Debug.Log($"SCBank: {ok} OK, {bad} missing or invalid");
        }
#endif
    }
}
