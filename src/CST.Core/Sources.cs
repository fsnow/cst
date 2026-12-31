using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CST.Navigation;

namespace CST;

public class Sources
{
	// Thread-safe lazy init: an unlocked "if (sources == null) sources = new Sources()" could
	// construct two instances under a startup/indexing race. (CORE-1)
	private static readonly Lazy<Sources> instance = new(() => new Sources());

	public static Sources Inst => instance.Value;

	// filename -> SourceType -> Source
	private Dictionary<string, Dictionary<SourceType, Source>> sourcesMap;

	// ===========================================
	// SharePoint path constants
	// ===========================================
	// Base paths within the _Source folder (SharePointService adds the _Source prefix)

	private const string Burmese1957Base = "01 - Burmese-CST/1957 edition";
	private const string Burmese2010Base = "01 - Burmese-CST/2010 edition";
	// The two editions added on 2026-12-22 (#1255) use the 1957 edition's file names, so their entries use the 1957
	// file-name constants. The 2014-2016 folders have the 1957 names too.
	private const string Burmese2014Base = "01 - Burmese-CST/2014-2016 edition";
	private const string Burmese2024Base = "01 - Burmese-CST/2024-2025 edition";

	// 1957 edition subdirectories
	private const string MulaVinaya1957 = "1 - Mula - Vinaya";
	private const string MulaSutta1957 = "2 - Mula - Sutta";
	private const string MulaAbhidhamma1957 = "3 - Mula - Abhidhamma";
	private const string Atthakatha1957 = "4 - Atthakatha";
	private const string Tika1957 = "5 - Tika_";

	// 2010 edition subdirectory
	private const string Mula2010 = "Mula";

	// Anya (other texts) base path and subdirectories
	private const string BurmeseAnyaBase = "01 - Burmese-CST/Anya";
	private const string Anya_Visuddhimagga = "1. Visuddhimagga";

	// Combined base paths
	private static string Burmese1957Vinaya => $"{Burmese1957Base}/{MulaVinaya1957}";
	private static string Burmese1957Sutta => $"{Burmese1957Base}/{MulaSutta1957}";
	private static string Burmese1957Abhidhamma => $"{Burmese1957Base}/{MulaAbhidhamma1957}";
	private static string Burmese1957Atthakatha => $"{Burmese1957Base}/{Atthakatha1957}";
	private static string Burmese1957Tika => $"{Burmese1957Base}/{Tika1957}";
	private static string Burmese2010Mula => $"{Burmese2010Base}/{Mula2010}";
	private static string Burmese2014Vinaya => $"{Burmese2014Base}/{MulaVinaya1957}";
	private static string Burmese2014Sutta => $"{Burmese2014Base}/{MulaSutta1957}";
	private static string Burmese2014Abhidhamma => $"{Burmese2014Base}/{MulaAbhidhamma1957}";
	private static string Burmese2024Atthakatha => $"{Burmese2024Base}/Atthakatha";
	private static string BurmeseAnyaVisuddhimagga => $"{BurmeseAnyaBase}/{Anya_Visuddhimagga}";
	// Anya groups 2–9 (folder names copied byte-for-byte from SharePoint). (#418)
	private static string BurmeseAnyaSangayana => $"{BurmeseAnyaBase}/2. Saṅgāyana-puccha vissajjanā";
	private static string BurmeseAnyaLedi => $"{BurmeseAnyaBase}/3. Leḍī sayāḍo gantha-saṅgaho";
	private static string BurmeseAnyaBuddhaVandana => $"{BurmeseAnyaBase}/4. Buddha-vandanā gantha-saṅgaho";
	private static string BurmeseAnyaVamsa => $"{BurmeseAnyaBase}/5. Vaṃsa-gantha-saṅgaho";
	private static string BurmeseAnyaByakarana => $"{BurmeseAnyaBase}/6. Byākaraṇa gantha-saṅgaho";
	private static string BurmeseAnyaNiti => $"{BurmeseAnyaBase}/7. Nīti-gantha-saṅgaho";
	private static string BurmeseAnyaPakinnaka => $"{BurmeseAnyaBase}/8. Pakiṇṇaka-gantha-saṅgaho";
	private static string BurmeseAnyaSihala => $"{BurmeseAnyaBase}/9. Sihaḷa-gantha-saṅgaho";

	// ===========================================
	// 1957 Edition PDF filenames
	// ===========================================

	// Vinaya
	private const string Vin_Parajika_1957 = "Pārājikapāḷi.pdf";
	private const string Vin_Pacittiya_1957 = "Pācittiyapāḷi.pdf";
	private const string Vin_Mahavagga_1957 = "Mahāvaggapāḷi.pdf";
	private const string Vin_Culavagga_1957 = "Cūḷavaggapāḷi.pdf";
	private const string Vin_Parivara_1957 = "Parivārapāḷi.pdf";

	// Sutta - DN
	private const string DN_Silakkhandhavagga_1957 = "Sīlakkhandhavaggapāḷi.pdf";
	private const string DN_Mahavagga_1957 = "Mahāvaggapāḷi.pdf";
	private const string DN_Pathikavagga_1957 = "Pāthikavaggapāḷi.pdf";

	// Sutta - MN
	private const string MN_Mulapannasa_1957 = "Mūlapaṇṇāsapāḷi.pdf";
	private const string MN_Majjhimapannasa_1957 = "Majjhimapaṇṇāsapāḷi.pdf";
	private const string MN_Uparipannasa_1957 = "Uparipaṇṇāsapāḷi.pdf";

	// Sutta - SN
	private const string SN_SagathaNidana_1957 = "Sagāthāvagga-Nidānavaggasaṃyuttapāḷi.pdf";
	private const string SN_KhandhaSalayatana_1957 = "Khandhavagga-Saḷāyatanavaggasaṃyuttapāḷi.pdf";
	private const string SN_Mahavagga_1957 = "Mahāvaggasaṃyuttapāḷi.pdf";

	// Sutta - AN
	private const string AN_EkakaCatukka_1957 = "Ekaka-Duka-Tika-Catukkanipātapāḷi.pdf";
	private const string AN_PancakaSattaka_1957 = "Pañcaka-Chakka-Sattakanipātapāḷi.pdf";
	private const string AN_AtthakaEkadasaka_1957 = "Aṭṭhaka-Navaka-Dasaka-Ekādasakanipātapāḷi.pdf";

	// Sutta - KN
	private const string KN_KhuddakaSuttanipata_1957 = "Khuddakapāṭha-Dhammapada-Udāna-Itivuttaka-Suttanipātapāḷi.pdf";
	private static readonly int[] KN_KhuddakaSuttanipata_1957_Missing = { 276, 277, 278 };
	private static readonly int[] KN_KhuddakaSuttanipata_1957_Extra = Enumerable.Repeat(219, 99).ToArray();
	private const string KN_VimanavattuTherigatha_1957 = "Vimānavatthu-Petavatthu-Theragāthā-Therīgāthāpāḷi.pdf";
	private const string KN_Apadana1_1957 = "Apadānapāḷi–1.pdf";
	private const string KN_Apadana2Buddhavamsa_1957 = "Apadānapāḷi–2- Buddhavaṃsa- Cariyāpiṭakapāḷi.pdf";
	private const string KN_Jataka1_1957 = "Jātakapāḷi-1.pdf";
	private const string KN_Jataka2_1957 = "Jātakapāḷi-2.pdf";
	private const string KN_Mahaniddesa_1957 = "Mahāniddesapāḷi.pdf";
	private const string KN_Culaniddesa_1957 = "Cūḷaniddesapāḷi.pdf";
	private const string KN_Patisambhidamagga_1957 = "Paṭisambhidāmaggapāḷi.pdf";
	private const string KN_NettiPetakopadesa_1957 = "Netti-Peṭakopadesapāḷi.pdf";
	private const string KN_Milindapanha_1957 = "Milindapañhapāḷi.pdf";

	// Abhidhamma
	private const string Abh_Dhammasangani_1957 = "Dhammasaṅgaṇīpāḷi.pdf";
	private const string Abh_Vibhanga_1957 = "Vibhaṅgapāḷi.pdf";
	private const string Abh_DhatukathaPuggalapannatti_1957 = "Dhātukathā-Puggalapaññattipāḷi.pdf";
	private const string Abh_Kathavatthu_1957 = "Kathāvatthupāḷi.pdf";
	private const string Abh_Yamaka1_1957 = "Yamakapāḷi-1.pdf";
	private const string Abh_Yamaka2_1957 = "Yamakapāḷi-2.pdf";
	private const string Abh_Yamaka3_1957 = "Yamakapāḷi-3.pdf";
	private const string Abh_Patthana1_1957 = "Paṭṭhānapāḷi-1.pdf";
	private const string Abh_Patthana2_1957 = "Paṭṭhānapāḷi-2.pdf";
	private const string Abh_Patthana3_1957 = "Paṭṭhānapāḷi-3.pdf";
	private const string Abh_Patthana4_1957 = "Paṭṭhānapāḷi-4.pdf";
	private const string Abh_Patthana5_1957 = "Paṭṭhānapāḷi-5.pdf";

	// ===========================================
	// 1957 Atthakatha (Commentary) PDF filenames
	// ===========================================

	// Vinaya Atthakatha
	private const string Att_Vin_Parajika1_1957 = "Pārājikakaṇḍa-aṭṭhakathā-1.pdf";
	private const string Att_Vin_Parajika2_1957 = "Pārājikakaṇḍa-aṭṭhakathā-2.pdf"; // vin01a vol. 2 (#546)
	private const string Att_Vin_Pacittiyadi_1957 = "Pācityādi-aṭṭhakathā.pdf";
	private const string Att_Vin_Culavagga_1957 = "Cūḷavaggādi-aṭṭhakathā.pdf";

	// DN Atthakatha
	private const string Att_DN_Silakkhandhavagga_1957 = "Sīlakkhandhavagga-aṭṭhakathā.pdf";
	private const string Att_DN_Mahavagga_1957 = "Mahāvagga-aṭṭhakathā.pdf";
	private const string Att_DN_Pathikavagga_1957 = "Pāthikavagga-aṭṭhakathā.pdf";

	// MN Atthakatha
	private const string Att_MN_Mulapannasa1_1957 = "Mūlapaṇṇāsa-aṭṭhakathā -1.pdf";
	private const string Att_MN_Mulapannasa2_1957 = "Mūlapaṇṇāsa-aṭṭhakathā -2.pdf"; // volume 2 (#546)
	private const string Att_MN_Majjhimapannasa_1957 = "Majjhimapaṇṇāsa-aṭṭhakathā.pdf";
	private const string Att_MN_Uparipannasa_1957 = "Uparipaṇṇāsa-aṭṭhakathā.pdf";

	// SN Atthakatha
	private const string Att_SN_Sagathavagga_1957 = "Sagāthāvagga-aṭṭhakathā.pdf";
	private const string Att_SN_NidanaKhandha_1957 = "Nidānavagga-Khandhavagga-aṭṭhakathā.pdf";
	private const string Att_SN_SalayatanaMaha_1957 = "Saḷāyatanavagga-Mahāvagga-aṭṭhakathā.pdf";

	// AN Atthakatha
	private const string Att_AN_Ekakanipata_1957 = "Ekakanipāta-aṭṭhakathā.pdf";
	private const string Att_AN_DukaTikaCatukka_1957 = "Duka-tika-catukkanipāta-aṭṭhakathā.pdf";
	private const string Att_AN_Pancakanipata_1957 = "Pañcakanipātādi-aṭṭhakathā.pdf";

	// KN Atthakatha
	private const string Att_KN_Khuddakapatha_1957 = "Khuddakapāṭha-aṭṭhakathā.pdf";
	private const string Att_KN_Dhammapada1_1957 = "Dhammapada-aṭṭhakathā-1.pdf";
	private const string Att_KN_Dhammapada2_1957 = "Dhammapada-aṭṭhakathā-2.pdf"; // volume 2 (#546)
	private const string Att_KN_Udana_1957 = "Udāna-aṭṭhakathā.pdf";
	private const string Att_KN_Itivuttaka_1957 = "Itivuttaka-aṭṭhakathā.pdf";
	private const string Att_KN_Suttanipata1_1957 = "Suttanipāta-aṭṭhakathā - 1.pdf";
	private const string Att_KN_Suttanipata2_1957 = "Suttanipāta-aṭṭhakathā - 2.pdf"; // volume 2 (#546)
	private const string Att_KN_Vimanavatthu_1957 = "Vimānavatthu-aṭṭhakathā.pdf";
	private const string Att_KN_Petavatthu_1957 = "Petavatthu-aṭṭhakathā.pdf";
	private const string Att_KN_Theragatha1_1957 = "Theragāthā-aṭṭhakathā-1.pdf";
	private const string Att_KN_Theragatha2_1957 = "Theragāthā-aṭṭhakathā-2.pdf";
	private const string Att_KN_Therigatha_1957 = "Therīgāthā-aṭṭhakathā.pdf";
	private const string Att_KN_Apadana1_1957 = "Apadāna-aṭṭhakathā-1.pdf";
	private const string Att_KN_Apadana2_1957 = "Apadāna-aṭṭhakathā-2.pdf"; // volume 2 (#546)
	private const string Att_KN_Buddhavamsa_1957 = "Buddhavaṃsa-aṭṭhakathā.pdf";
	private const string Att_KN_Cariyapitaka_1957 = "Cariyāpiṭaka-aṭṭhakathā.pdf";
	private const string Att_KN_Jataka1_1957 = "Jātaka-aṭṭhakathā-1.pdf";
	private const string Att_KN_Jataka2_1957 = "Jātaka-aṭṭhakathā-2.pdf";
	private const string Att_KN_Jataka3_1957 = "Jātaka-aṭṭhakathā-3.pdf";
	private const string Att_KN_Jataka4_1957 = "Jātaka-aṭṭhakathā-4.pdf";
	private const string Att_KN_Jataka5_1957 = "Jātaka-aṭṭhakathā-5.pdf";
	private const string Att_KN_Jataka6_1957 = "Jātaka-aṭṭhakathā-6.pdf";
	private const string Att_KN_Jataka7_1957 = "Jātaka-aṭṭhakathā-7.pdf";
	private const string Att_KN_Mahaniddesa_1957 = "Mahāniddesa-aṭṭhakathā.pdf";
	private const string Att_KN_CulaniddesaNetti_1957 = "Cūḷaniddesa-aṭṭhakathā Netti-aṭṭhakathā.pdf";
	private const string Att_KN_Patisambhida1_1957 = "Paṭisambhidāmagga-aṭṭhakathā-1.pdf";
	private const string Att_KN_Patisambhida2_1957 = "Paṭisambhidāmagga-aṭṭhakathā-2.pdf"; // volume 2 (#546)

	// Abhidhamma Atthakatha
	private const string Att_Abh_Dhammasangani_1957 = "Dhammasaṅgaṇī-aṭṭhakathā.pdf";
	private const string Att_Abh_Vibhanga_1957 = "Vibhaṅga-aṭṭhakathā.pdf";
	private const string Att_Abh_Pancappakarana_1957 = "Pañcappakaraṇa-aṭṭhakathā.pdf";

	// Visuddhimagga, in the 2024-2025 Atthakatha folder only
	private const string Att_Visuddhimagga1_2024 = "Visuddhimagga-1.pdf";
	private const string Att_Visuddhimagga2_2024 = "Visuddhimagga-2.pdf";

	// ===========================================
	// 1957 Tika (Sub-Commentary) PDF filenames
	// ===========================================

	// DN Tika
	private const string Tik_DN_Silakkhandhavagga_1957 = "Sīlakkhandhavagga-ṭīkā.pdf";
	private const string Tik_DN_Mahavagga_1957 = "Mahāvagga-ṭīkā.pdf";
	private const string Tik_DN_Pathikavagga_1957 = "Pāthikavagga-ṭīkā.pdf";

	// MN Tika
	private const string Tik_MN_Mulapannasa1_1957 = "Mūlapaṇṇāsa-ṭīkā-1.pdf";
	private const string Tik_MN_Mulapannasa2_1957 = "Mūlapaṇṇāsa-ṭīkā-2.pdf";
	private const string Tik_MN_MajjhimaUpari_1957 = "Majjhimapaṇṇāsa-Uparipaṇṇāsa-ṭīkā.pdf";

	// SN Tika
	private const string Tik_SN_Samyutta1_1957 = "Saṃyuttaṭīkā -1.pdf";
	private const string Tik_SN_Samyutta2_1957 = "Saṃyuttaṭīkā -2.pdf";

	// AN Tika
	private const string Tik_AN_Ekakanipata_1957 = "Ekakanipāta-ṭīkā.pdf";
	private const string Tik_AN_DukaTikaCatukka_1957 = "Duka-tika-catukkanipāta-ṭīkā.pdf";
	private const string Tik_AN_Pancakanipata_1957 = "Pañcakanipātādi-ṭīkā.pdf";

	// KN Tika
	private const string Tik_KN_Netti_1957 = "Nettiṭīkā - Nettivibhāvinī.pdf";

	// Vinaya Tika (Saratthadipani)
	private const string Tik_Vin_Saratthadipani1_1957 = "Sāratthadīpanī-ṭīkā-1.pdf";
	private const string Tik_Vin_Saratthadipani2_1957 = "Sāratthadīpanī-ṭīkā-2.pdf";
	private const string Tik_Vin_Saratthadipani3_1957 = "Sāratthadīpanī-ṭīkā-3.pdf";

	// Abhidhamma Tika (Mulatika + Anutika combined)
	private const string Tik_Abh_Dhammasangani_1957 = "Dhammasaṅgaṇī-mūlaṭīkā-anuṭīkā.pdf";
	private const string Tik_Abh_Vibhanga_1957 = "Vibhaṅga-mūlaṭīkā-anuṭīkā.pdf";
	private const string Tik_Abh_Pancappakarana_1957 = "Pañcappakaraṇa-mūlaṭīkā-anuṭīkā.pdf";

	// Ṭīkā folder: the Sīlakkhandhavagga-abhinavaṭīkā, the Vinaya ṭīkās and the later Abhidhamma texts
	private const string Tik_DN_SilakkhandhaAbhinava1_1957 = "Sīlakkhandhavagga-abhinavaṭīkā-1.pdf";
	private const string Tik_DN_SilakkhandhaAbhinava2_1957 = "Sīlakkhandhavagga-abhinavaṭīkā-2.pdf";
	private const string Tik_Vin_Dvematika_1957 = "Dvematika_Bhikkhupatimokkha_Bhikkhunipatimokkhapatha.pdf"; // a separate edition of the pātimokkha texts, print 1-129; unmapped
	private const string Tik_Vin_Kankhavitarani_1957 = "Kaṅkhāvitaraṇī-aṭṭhakathā.pdf";
	private const string Tik_Vin_Vinayasangaha_1957 = "Vinayasaṅgahaṭṭhakathā.pdf";
	private const string Tik_Vin_Vajirabuddhi_1957 = "Vajirabuddhi-ṭīkā.pdf";
	private const string Tik_Vin_Vimativinodani1_1957 = "Vimativinodanī-ṭīkā-1.pdf";
	private const string Tik_Vin_Vimativinodani2_1957 = "Vimativinodanī-ṭīkā-2.pdf"; // vin07t vol. 2 (#546)
	private const string Tik_Vin_Vinayalankara1_1957 = "Vinayalankara Tika Part - 1.pdf";
	private const string Tik_Vin_Vinayalankara2_1957 = "Vinayalankara Tika - 2.pdf"; // vin08t vol. 2 (#546)
	private const string Tik_Vin_KankhaPurana_1957 = "Kaṅkhāvitaraṇī purāṇa-abhinava-ṭīkā.pdf";
	private const string Tik_Vin_Vinayavinicchaya_1957 = "Vinayavinicchayo-uttaravinicchayo.pdf";
	private const string Tik_Vin_VinayavinicchayaTika1_1957 = "Vinayavinicchaya Tika Part 1.pdf";
	private const string Tik_Vin_VinayavinicchayaTika2_1957 = "Vinayavinicchaya Tika Part 2.pdf"; // vin11t vol. 2 (#546). Print 500-501 are placeholder pages, so no MissingPages.
	private const string Tik_Vin_Pacityadiyojana_1957 = "Pacityadiyojanapali-1-2.pdf";
	private const string Tik_Vin_Khuddasikkha_1957 = "Khuddasikkhā-mūlasikkhā.pdf";
	private const string Tik_Abh_Abhidhammavatara_1957 = "Abhidhammavatara etc..pdf";
	private const string Tik_Abh_AbhidhammatthaSangaha_1957 = "Tika-Abhidhammatthasangaho.pdf";
	private const string Tik_Abh_AbhidhammavataraTika1_1957 = "Abhidhammāvatāra purāṇa-abhinava-ṭīkā-1.pdf";
	private const string Tik_Abh_AbhidhammavataraTika2_1957 = "Abhidhammavatara Abhinava Tika-2.pdf"; // abh08t vol. 2 (#546)
	private const string Tik_Abh_Mohavicchedani_1957 = "Mohavicchedanī (abhidhammamātikā).pdf";

	// ===========================================
	// Anya (Other Texts) PDF filenames
	// ===========================================

	// Visuddhimagga and Mahatika
	private const string Anya_Visuddhimagga1 = "1. Visuddhimagga-1.pdf";
	private const string Anya_Visuddhimagga2 = "2. Visuddhimagga-2.pdf";
	private const string Anya_VisuddhimaggaMahatika1 = "3. Visuddhimagga-Mahāṭīkā-1.pdf";
	private const string Anya_VisuddhimaggaMahatika2 = "4. Visuddhimagga-Mahāṭīkā-2.pdf";
	private const string Anya_VisuddhimaggaNidanakatha = "5. Visuddhimagga-Nidānakathā.pdf";

	// ===========================================
	// 2010 Edition PDF filenames
	// ===========================================

	// Vinaya
	private const string Vin_Parajika_2010 = "001-Pārājikapāḷi.pdf";
	private const string Vin_Pacittiya_2010 = "002-Pācittiyapāḷi.pdf";
	private const string Vin_Mahavagga_2010 = "003-Mahāvaggapāḷi.pdf";
	private const string Vin_Culavagga_2010 = "004-Cūḷavaggapāḷi.pdf";
	private const string Vin_Parivara_2010 = "005-Parivārapāḷi.pdf";

	// Sutta - DN
	private const string DN_Silakkhandhavagga_2010 = "006-Sīlakkhandhavaggapāḷi.pdf";
	private const string DN_Mahavagga_2010 = "007-Mahāvaggapāḷi.pdf";
	private const string DN_Pathikavagga_2010 = "008-Pāthikavaggapāḷi.pdf";

	// Sutta - MN
	private const string MN_Mulapannasa_2010 = "009-Mūlapaṇṇāsapāḷi (only pp1-197).pdf";
	private const string MN_Majjhimapannasa_2010 = "010-Majjhimapaṇṇāsapāḷi.pdf";
	private const string MN_Uparipannasa_2010 = "011-Uparipaṇṇāsapāḷi.pdf";

	// Sutta - SN
	private const string SN_SagathaNidana_2010 = "012-Sagāthāvagga-Nidānavaggasaṃyuttapāḷi.pdf";
	private const string SN_KhandhaSalayatana_2010 = "013-Khandhavagga-Saḷāyatanavaggasaṃyuttapāḷi.pdf";
	private const string SN_Mahavagga_2010 = "014-Mahāvaggasaṃyuttapāḷi.pdf";

	// Sutta - AN
	private const string AN_EkakaCatukka_2010 = "015-Ekaka-Duka-Tika-Catukkanipātapāḷi.pdf";
	private const string AN_PancakaSattaka_2010 = "016-Pañcaka-Chakka-Sattaka-nipātapāḷi.pdf";
	private const string AN_AtthakaEkadasaka_2010 = "017-Aṭṭhaka-Navaka-Dasaka-Ekādasakanipātapāḷi.pdf";

	// Sutta - KN
	private const string KN_Patisambhidamagga_2010 = "018-Paṭisambhidāmaggapāḷi.pdf";
	private const string KN_KhuddakaSuttanipata_2010 = "019-Khuddakapāṭha-Dhammapada-Udāna-Itivuttaka-Suttanipātapāḷi.pdf";
	private const string KN_VimanavattuTherigatha_2010 = "020-Vimānavatthu-PetavatthuTheragāthā-Therīgāthāpāḷi.pdf";
	private const string KN_Apadana1_2010 = "021-Apadānapāḷi - 1.pdf";
	private const string KN_Apadana2Buddhavamsa_2010 = "022-Apadānapāḷi – 2 Buddhavaṃsa- Cariyāpiṭakapāḷi (2010).pdf"; // SharePoint also holds a (2005) printing
	private const string KN_Jataka1_2010 = "023-Jātakapāḷi-1.pdf";
	private const string KN_Jataka2_2010 = "024-Jātakapāḷi-2.pdf";
	private const string KN_Mahaniddesa_2010 = "025-Mahāniddesapāḷi.pdf";
	private const string KN_Culaniddesa_2010 = "026-Cūḷaniddesapāḷi.pdf";
	private const string KN_NettiPetakopadesa_2010 = "027-Netti-Peṭakopadesapāḷi.pdf";
	private const string KN_Milindapanha_2010 = "028-Milindapañhapāḷi.pdf";

	// Abhidhamma
	private const string Abh_Dhammasangani_2010 = "029-Dhammasaṅgaṇīpāḷi.pdf";
	private const string Abh_Vibhanga_2010 = "030-Vibhaṅgapāḷi.pdf";
	private const string Abh_DhatukathaPuggalapannatti_2010 = "031-Dhātukathā-Puggalapaññattipāḷi.pdf";
	private const string Abh_Kathavatthu_2010 = "032-Kathāvatthupāḷi.pdf";
	private const string Abh_Yamaka1_2010 = "033-Yamakapāḷi-1.pdf";
	private const string Abh_Yamaka2_2010 = "034-Yamakapāḷi-2.pdf";
	private const string Abh_Yamaka3_2010 = "035-Yamakapāḷi-3.pdf";
	private const string Abh_Patthana1_2010 = "036-Paṭṭhānapāḷi-1.pdf";
	private const string Abh_Patthana2_2010 = "037-Paṭṭhānapāḷi-2.pdf";
	private const string Abh_Patthana3_2010 = "038-Paṭṭhānapāḷi-3.pdf";
	private const string Abh_Patthana4_2010 = "039-Paṭṭhānapāḷi-4.pdf";
	private const string Abh_Patthana5_2010 = "040-Paṭṭhānapāḷi-5.pdf";

	// ===========================================
	// Print years
	// ===========================================

	/// <summary>
	/// The year each PDF of the 2014-2016 and 2024-2025 editions was printed, by its path: the year the Sources menu
	/// and the PDF tab show. [fsnow, 2026-12-30] "all the ones that say 2024-2025 or other ranges, I'd like to check
	/// those dates too and put the exact one". Read from the title pages and the printer's lines (#1279). A PDF added
	/// to either edition needs its year here.
	/// </summary>
	private static readonly Dictionary<string, int> printYears = BuildPrintYears();

	private static Dictionary<string, int> BuildPrintYears()
	{
		var years = new Dictionary<string, int>();
		void Add(int year, string folder, params string[] files)
		{
			foreach (var file in files)
				years.Add($"{folder}/{file}", year);
		}

		// 2014-2016 edition
		Add(2015, Burmese2014Vinaya, Vin_Parajika_1957, Vin_Pacittiya_1957, Vin_Culavagga_1957, Vin_Parivara_1957);
		Add(2022, Burmese2014Vinaya, Vin_Mahavagga_1957);   // a later printing than the rest of its folder
		Add(2015, Burmese2014Sutta,
			DN_Silakkhandhavagga_1957, DN_Mahavagga_1957, DN_Pathikavagga_1957,
			SN_SagathaNidana_1957, SN_KhandhaSalayatana_1957,
			AN_EkakaCatukka_1957, AN_PancakaSattaka_1957, AN_AtthakaEkadasaka_1957,
			KN_VimanavattuTherigatha_1957, KN_Patisambhidamagga_1957);
		// Majjhimapannasa has two title pages, 2014 (PDF 6) and 2016 (PDF 481), and a printer's line of 18-2-2016
		// (PDF 480). [fsnow, 2026-12-30] "Let's say 2016"
		Add(2016, Burmese2014Sutta,
			MN_Mulapannasa_1957, MN_Majjhimapannasa_1957, MN_Uparipannasa_1957, SN_Mahavagga_1957,
			KN_KhuddakaSuttanipata_1957, KN_Apadana1_1957, KN_Apadana2Buddhavamsa_1957, KN_Jataka1_1957, KN_Jataka2_1957,
			KN_Mahaniddesa_1957, KN_Culaniddesa_1957, KN_NettiPetakopadesa_1957, KN_Milindapanha_1957);
		Add(2015, Burmese2014Abhidhamma,
			Abh_Dhammasangani_1957, Abh_Vibhanga_1957, Abh_DhatukathaPuggalapannatti_1957, Abh_Kathavatthu_1957,
			Abh_Yamaka1_1957, Abh_Yamaka2_1957, Abh_Yamaka3_1957,
			Abh_Patthana1_1957, Abh_Patthana2_1957, Abh_Patthana3_1957, Abh_Patthana4_1957, Abh_Patthana5_1957);

		// 2024-2025 edition
		Add(2024, Burmese2024Atthakatha,
			Att_Vin_Parajika1_1957, Att_Vin_Parajika2_1957, Att_Vin_Pacittiyadi_1957, Att_Vin_Culavagga_1957, Tik_Vin_Kankhavitarani_1957,
			Att_DN_Silakkhandhavagga_1957, Att_DN_Mahavagga_1957, Att_DN_Pathikavagga_1957,
			Att_MN_Mulapannasa1_1957, Att_MN_Mulapannasa2_1957, Att_MN_Majjhimapannasa_1957, Att_MN_Uparipannasa_1957,
			Att_SN_Sagathavagga_1957, Att_SN_NidanaKhandha_1957, Att_SN_SalayatanaMaha_1957,
			Att_AN_Ekakanipata_1957, Att_AN_DukaTikaCatukka_1957, Att_AN_Pancakanipata_1957,
			Att_KN_Khuddakapatha_1957, Att_KN_Dhammapada1_1957, Att_KN_Dhammapada2_1957, Att_KN_Udana_1957, Att_KN_Itivuttaka_1957,
			Att_KN_Jataka1_1957, Att_KN_Jataka2_1957, Att_KN_Jataka3_1957, Att_KN_Jataka7_1957,
			Att_KN_Patisambhida1_1957, Att_KN_Patisambhida2_1957,
			Att_Abh_Dhammasangani_1957, Att_Abh_Vibhanga_1957, Att_Abh_Pancappakarana_1957);
		Add(2025, Burmese2024Atthakatha,
			Tik_Vin_Vinayasangaha_1957,
			Att_KN_Suttanipata1_1957, Att_KN_Suttanipata2_1957, Att_KN_Vimanavatthu_1957, Att_KN_Petavatthu_1957,
			Att_KN_Theragatha1_1957, Att_KN_Theragatha2_1957, Att_KN_Therigatha_1957,
			Att_KN_Apadana1_1957, Att_KN_Apadana2_1957, Att_KN_Buddhavamsa_1957, Att_KN_Cariyapitaka_1957,
			Att_KN_Jataka4_1957, Att_KN_Jataka5_1957, Att_KN_Jataka6_1957,
			Att_KN_Mahaniddesa_1957, Att_KN_CulaniddesaNetti_1957,
			Att_Visuddhimagga1_2024, Att_Visuddhimagga2_2024);
		return years;
	}

	private Sources()
	{
		sourcesMap = new Dictionary<string, Dictionary<SourceType, Source>>();

		// =============================================
		// 1957 Edition Mappings
		// =============================================

		// --- Vinaya Pitaka ---
		addSource("vin01m.mul.xml", SourceType.Burmese1957, 23, $"{Burmese1957Vinaya}/{Vin_Parajika_1957}");
		addSource("vin02m1.mul.xml", SourceType.Burmese1957, 15, $"{Burmese1957Vinaya}/{Vin_Pacittiya_1957}");
		addSource("vin02m2.mul.xml", SourceType.Burmese1957, 15, $"{Burmese1957Vinaya}/{Vin_Mahavagga_1957}");
		addSource("vin02m3.mul.xml", SourceType.Burmese1957, 11, $"{Burmese1957Vinaya}/{Vin_Culavagga_1957}", new[] { 282, 283 });
		addSource("vin02m4.mul.xml", SourceType.Burmese1957, 15, $"{Burmese1957Vinaya}/{Vin_Parivara_1957}");

		// --- Sutta Pitaka - Dīgha Nikāya ---
		addSource("s0101m.mul.xml", SourceType.Burmese1957, 19, $"{Burmese1957Sutta}/{DN_Silakkhandhavagga_1957}");
		addSource("s0102m.mul.xml", SourceType.Burmese1957, 10, $"{Burmese1957Sutta}/{DN_Mahavagga_1957}");
		addSource("s0103m.mul.xml", SourceType.Burmese1957, 10, $"{Burmese1957Sutta}/{DN_Pathikavagga_1957}");

		// --- Sutta Pitaka - Majjhima Nikāya ---
		addSource("s0201m.mul.xml", SourceType.Burmese1957, 16, $"{Burmese1957Sutta}/{MN_Mulapannasa_1957}");
		addSource("s0202m.mul.xml", SourceType.Burmese1957, 7, $"{Burmese1957Sutta}/{MN_Majjhimapannasa_1957}");
		addSource("s0203m.mul.xml", SourceType.Burmese1957, 7, $"{Burmese1957Sutta}/{MN_Uparipannasa_1957}");

		// --- Sutta Pitaka - Saṃyutta Nikāya ---
		addSource("s0301m.mul.xml", SourceType.Burmese1957, 38, $"{Burmese1957Sutta}/{SN_SagathaNidana_1957}", extraPagesAfter: new[] { 155, 155 });
		addSource("s0302m.mul.xml", SourceType.Burmese1957, 40, $"{Burmese1957Sutta}/{SN_SagathaNidana_1957}");
		addSource("s0303m.mul.xml", SourceType.Burmese1957, 19, $"{Burmese1957Sutta}/{SN_KhandhaSalayatana_1957}");
		addSource("s0304m.mul.xml", SourceType.Burmese1957, 19, $"{Burmese1957Sutta}/{SN_KhandhaSalayatana_1957}");
		addSource("s0305m.mul.xml", SourceType.Burmese1957, 19, $"{Burmese1957Sutta}/{SN_Mahavagga_1957}");

		// --- Sutta Pitaka - Aṅguttara Nikāya ---
		// Each scan lacks the blank print page before its last nipāta (306, 394, 514), so that book starts one page lower.
		addSource("s0401m.mul.xml", SourceType.Burmese1957, 32, $"{Burmese1957Sutta}/{AN_EkakaCatukka_1957}");
		addSource("s0402m1.mul.xml", SourceType.Burmese1957, 32, $"{Burmese1957Sutta}/{AN_EkakaCatukka_1957}");
		addSource("s0402m2.mul.xml", SourceType.Burmese1957, 32, $"{Burmese1957Sutta}/{AN_EkakaCatukka_1957}");
		addSource("s0402m3.mul.xml", SourceType.Burmese1957, 31, $"{Burmese1957Sutta}/{AN_EkakaCatukka_1957}");
		addSource("s0403m1.mul.xml", SourceType.Burmese1957, 19, $"{Burmese1957Sutta}/{AN_PancakaSattaka_1957}");
		addSource("s0403m2.mul.xml", SourceType.Burmese1957, 19, $"{Burmese1957Sutta}/{AN_PancakaSattaka_1957}");
		addSource("s0403m3.mul.xml", SourceType.Burmese1957, 18, $"{Burmese1957Sutta}/{AN_PancakaSattaka_1957}");
		addSource("s0404m1.mul.xml", SourceType.Burmese1957, 23, $"{Burmese1957Sutta}/{AN_AtthakaEkadasaka_1957}");
		addSource("s0404m2.mul.xml", SourceType.Burmese1957, 23, $"{Burmese1957Sutta}/{AN_AtthakaEkadasaka_1957}");
		addSource("s0404m3.mul.xml", SourceType.Burmese1957, 23, $"{Burmese1957Sutta}/{AN_AtthakaEkadasaka_1957}");
		addSource("s0404m4.mul.xml", SourceType.Burmese1957, 22, $"{Burmese1957Sutta}/{AN_AtthakaEkadasaka_1957}");

		// --- Sutta Pitaka - Khuddaka Nikāya ---
		addSource("s0501m.mul.xml", SourceType.Burmese1957, 25, $"{Burmese1957Sutta}/{KN_KhuddakaSuttanipata_1957}");
		addSource("s0502m.mul.xml", SourceType.Burmese1957, 24, $"{Burmese1957Sutta}/{KN_KhuddakaSuttanipata_1957}");
		addSource("s0503m.mul.xml", SourceType.Burmese1957, 24, $"{Burmese1957Sutta}/{KN_KhuddakaSuttanipata_1957}");
		// Checked by hand in the scan (2026-11-13):
		//  - after print 219 (PDF 241) the scan starts over at print 120 (PDF 242) and reaches print 220
		//    at PDF 341: 99 extra pages;
		//  - print 275 is labelled "279" in the scan; it holds the start of ¶112, as the XML's M 275 does;
		//  - print 276-277, the end of the Itivuttaka, are not in the scan, nor is the blank 278; the
		//    next PDF page is the first page of the Suttanipāta.
		addSource("s0504m.mul.xml", SourceType.Burmese1957, 23, $"{Burmese1957Sutta}/{KN_KhuddakaSuttanipata_1957}",
			KN_KhuddakaSuttanipata_1957_Missing, extraPagesAfter: KN_KhuddakaSuttanipata_1957_Extra);
		addSource("s0505m.mul.xml", SourceType.Burmese1957, 23, $"{Burmese1957Sutta}/{KN_KhuddakaSuttanipata_1957}",
			KN_KhuddakaSuttanipata_1957_Missing, extraPagesAfter: KN_KhuddakaSuttanipata_1957_Extra);
		// The scan lacks the blank print 126 and 376, so the books after each gap start one page lower.
		addSource("s0506m.mul.xml", SourceType.Burmese1957, 17, $"{Burmese1957Sutta}/{KN_VimanavattuTherigatha_1957}");
		addSource("s0507m.mul.xml", SourceType.Burmese1957, 16, $"{Burmese1957Sutta}/{KN_VimanavattuTherigatha_1957}");
		addSource("s0508m.mul.xml", SourceType.Burmese1957, 16, $"{Burmese1957Sutta}/{KN_VimanavattuTherigatha_1957}");
		addSource("s0509m.mul.xml", SourceType.Burmese1957, 15, $"{Burmese1957Sutta}/{KN_VimanavattuTherigatha_1957}");
		addSource("s0510m1.mul.xml", SourceType.Burmese1957, 20, $"{Burmese1957Sutta}/{KN_Apadana1_1957}");
		addSource("s0510m2.mul.xml", SourceType.Burmese1957, 16, $"{Burmese1957Sutta}/{KN_Apadana2Buddhavamsa_1957}", new[] { 186, 214, 215 });
		addSource("s0511m.mul.xml", SourceType.Burmese1957, 13, $"{Burmese1957Sutta}/{KN_Apadana2Buddhavamsa_1957}");
		addSource("s0512m.mul.xml", SourceType.Burmese1957, 13, $"{Burmese1957Sutta}/{KN_Apadana2Buddhavamsa_1957}");
		addSource("s0513m.mul.xml", SourceType.Burmese1957, 27, $"{Burmese1957Sutta}/{KN_Jataka1_1957}", new[] { 80, 81, 264, 265, 270, 271 });
		addSource("s0514m.mul.xml", SourceType.Burmese1957, 5, $"{Burmese1957Sutta}/{KN_Jataka2_1957}");
		addSource("s0515m.mul.xml", SourceType.Burmese1957, 5, $"{Burmese1957Sutta}/{KN_Mahaniddesa_1957}", extraPagesAfter: new[] { 215, 215 });
		addSource("s0516m.mul.xml", SourceType.Burmese1957, 6, $"{Burmese1957Sutta}/{KN_Culaniddesa_1957}");
		addSource("s0517m.mul.xml", SourceType.Burmese1957, 10, $"{Burmese1957Sutta}/{KN_Patisambhidamagga_1957}", new[] { 214, 215, 374, 375 });
		addSource("s0519m.mul.xml", SourceType.Burmese1957, 7, $"{Burmese1957Sutta}/{KN_NettiPetakopadesa_1957}", new[] { 156, 157 });
		addSource("s0518m.nrf.xml", SourceType.Burmese1957, 15, $"{Burmese1957Sutta}/{KN_Milindapanha_1957}");
		addSource("s0520m.nrf.xml", SourceType.Burmese1957, 5, $"{Burmese1957Sutta}/{KN_NettiPetakopadesa_1957}");

		// --- Abhidhamma Pitaka ---
		addSource("abh01m.mul.xml", SourceType.Burmese1957, 19, $"{Burmese1957Abhidhamma}/{Abh_Dhammasangani_1957}");
		addSource("abh02m.mul.xml", SourceType.Burmese1957, 11, $"{Burmese1957Abhidhamma}/{Abh_Vibhanga_1957}");
		// abh03m1 = Dhatukatha, abh03m2 = Puggalapannatti (both in combined PDF)
		addSource("abh03m1.mul.xml", SourceType.Burmese1957, 8, $"{Burmese1957Abhidhamma}/{Abh_DhatukathaPuggalapannatti_1957}");
		addSource("abh03m2.mul.xml", SourceType.Burmese1957, 8, $"{Burmese1957Abhidhamma}/{Abh_DhatukathaPuggalapannatti_1957}");
		addSource("abh03m3.mul.xml", SourceType.Burmese1957, 16, $"{Burmese1957Abhidhamma}/{Abh_Kathavatthu_1957}");
		addSource("abh03m4.mul.xml", SourceType.Burmese1957, 10, $"{Burmese1957Abhidhamma}/{Abh_Yamaka1_1957}", new[] { 16 }, extraPagesAfter: new[] { 19, 19 });
		addSource("abh03m5.mul.xml", SourceType.Burmese1957, 12, $"{Burmese1957Abhidhamma}/{Abh_Yamaka2_1957}");
		addSource("abh03m6.mul.xml", SourceType.Burmese1957, 10, $"{Burmese1957Abhidhamma}/{Abh_Yamaka3_1957}");
		addSource("abh03m7.mul.xml", SourceType.Burmese1957, 30, $"{Burmese1957Abhidhamma}/{Abh_Patthana1_1957}");
		addSource("abh03m8.mul.xml", SourceType.Burmese1957, 28, $"{Burmese1957Abhidhamma}/{Abh_Patthana2_1957}", extraPagesAfter: new[] { 95, 95 }); // scan repeats print pages 94-95
		addSource("abh03m9.mul.xml", SourceType.Burmese1957, 7, $"{Burmese1957Abhidhamma}/{Abh_Patthana3_1957}", new[] { 506, 507 });
		addSource("abh03m10.mul.xml", SourceType.Burmese1957, 10, $"{Burmese1957Abhidhamma}/{Abh_Patthana4_1957}", new[] { 280, 281, 466 });
		addSource("abh03m11.mul.xml", SourceType.Burmese1957, 6, $"{Burmese1957Abhidhamma}/{Abh_Patthana5_1957}", new[] { 62, 122, 158, 196, 214, 306, 326, 348, 376, 402, 424 });

		// =============================================
		// 2010 Edition Mappings
		// =============================================

		// --- Vinaya Pitaka ---
		addSource("vin01m.mul.xml", SourceType.Burmese2010, 25, $"{Burmese2010Mula}/{Vin_Parajika_2010}");
		addSource("vin02m1.mul.xml", SourceType.Burmese2010, 19, $"{Burmese2010Mula}/{Vin_Pacittiya_2010}");
		addSource("vin02m2.mul.xml", SourceType.Burmese2010, 19, $"{Burmese2010Mula}/{Vin_Mahavagga_2010}");
		addSource("vin02m3.mul.xml", SourceType.Burmese2010, 15, $"{Burmese2010Mula}/{Vin_Culavagga_2010}");
		addSource("vin02m4.mul.xml", SourceType.Burmese2010, 19, $"{Burmese2010Mula}/{Vin_Parivara_2010}");

		// --- Sutta Pitaka - Dīgha Nikāya ---
		addSource("s0101m.mul.xml", SourceType.Burmese2010, 23, $"{Burmese2010Mula}/{DN_Silakkhandhavagga_2010}");
		addSource("s0102m.mul.xml", SourceType.Burmese2010, 13, $"{Burmese2010Mula}/{DN_Mahavagga_2010}");
		addSource("s0103m.mul.xml", SourceType.Burmese2010, 13, $"{Burmese2010Mula}/{DN_Pathikavagga_2010}");

		// --- Sutta Pitaka - Majjhima Nikāya ---
		addSource("s0201m.mul.xml", SourceType.Burmese2010, 19, $"{Burmese2010Mula}/{MN_Mulapannasa_2010}", new[] { 379 });
		addSource("s0202m.mul.xml", SourceType.Burmese2010, 11, $"{Burmese2010Mula}/{MN_Majjhimapannasa_2010}");
		addSource("s0203m.mul.xml", SourceType.Burmese2010, 11, $"{Burmese2010Mula}/{MN_Uparipannasa_2010}", new[] { 202, 203 });

		// --- Sutta Pitaka - Saṃyutta Nikāya ---
		addSource("s0301m.mul.xml", SourceType.Burmese2010, 43, $"{Burmese2010Mula}/{SN_SagathaNidana_2010}");
		addSource("s0302m.mul.xml", SourceType.Burmese2010, 43, $"{Burmese2010Mula}/{SN_SagathaNidana_2010}");
		addSource("s0303m.mul.xml", SourceType.Burmese2010, 23, $"{Burmese2010Mula}/{SN_KhandhaSalayatana_2010}");
		addSource("s0304m.mul.xml", SourceType.Burmese2010, 23, $"{Burmese2010Mula}/{SN_KhandhaSalayatana_2010}");
		addSource("s0305m.mul.xml", SourceType.Burmese2010, 23, $"{Burmese2010Mula}/{SN_Mahavagga_2010}");

		// --- Sutta Pitaka - Aṅguttara Nikāya ---
		addSource("s0401m.mul.xml", SourceType.Burmese2010, 35, $"{Burmese2010Mula}/{AN_EkakaCatukka_2010}");
		addSource("s0402m1.mul.xml", SourceType.Burmese2010, 35, $"{Burmese2010Mula}/{AN_EkakaCatukka_2010}");
		addSource("s0402m2.mul.xml", SourceType.Burmese2010, 35, $"{Burmese2010Mula}/{AN_EkakaCatukka_2010}");
		addSource("s0402m3.mul.xml", SourceType.Burmese2010, 35, $"{Burmese2010Mula}/{AN_EkakaCatukka_2010}");
		addSource("s0403m1.mul.xml", SourceType.Burmese2010, 23, $"{Burmese2010Mula}/{AN_PancakaSattaka_2010}");
		addSource("s0403m2.mul.xml", SourceType.Burmese2010, 23, $"{Burmese2010Mula}/{AN_PancakaSattaka_2010}");
		addSource("s0403m3.mul.xml", SourceType.Burmese2010, 23, $"{Burmese2010Mula}/{AN_PancakaSattaka_2010}");
		addSource("s0404m1.mul.xml", SourceType.Burmese2010, 27, $"{Burmese2010Mula}/{AN_AtthakaEkadasaka_2010}");
		addSource("s0404m2.mul.xml", SourceType.Burmese2010, 27, $"{Burmese2010Mula}/{AN_AtthakaEkadasaka_2010}");
		addSource("s0404m3.mul.xml", SourceType.Burmese2010, 27, $"{Burmese2010Mula}/{AN_AtthakaEkadasaka_2010}");
		addSource("s0404m4.mul.xml", SourceType.Burmese2010, 27, $"{Burmese2010Mula}/{AN_AtthakaEkadasaka_2010}");

		// --- Sutta Pitaka - Khuddaka Nikāya ---
		addSource("s0501m.mul.xml", SourceType.Burmese2010, 29, $"{Burmese2010Mula}/{KN_KhuddakaSuttanipata_2010}");
		addSource("s0502m.mul.xml", SourceType.Burmese2010, 29, $"{Burmese2010Mula}/{KN_KhuddakaSuttanipata_2010}");
		addSource("s0503m.mul.xml", SourceType.Burmese2010, 29, $"{Burmese2010Mula}/{KN_KhuddakaSuttanipata_2010}");
		addSource("s0504m.mul.xml", SourceType.Burmese2010, 29, $"{Burmese2010Mula}/{KN_KhuddakaSuttanipata_2010}", new[] { 244, 245 });
		addSource("s0505m.mul.xml", SourceType.Burmese2010, 27, $"{Burmese2010Mula}/{KN_KhuddakaSuttanipata_2010}");
		addSource("s0506m.mul.xml", SourceType.Burmese2010, 21, $"{Burmese2010Mula}/{KN_VimanavattuTherigatha_2010}", new[] { 120, 121 });
		addSource("s0507m.mul.xml", SourceType.Burmese2010, 19, $"{Burmese2010Mula}/{KN_VimanavattuTherigatha_2010}");
		addSource("s0508m.mul.xml", SourceType.Burmese2010, 19, $"{Burmese2010Mula}/{KN_VimanavattuTherigatha_2010}");
		addSource("s0509m.mul.xml", SourceType.Burmese2010, 19, $"{Burmese2010Mula}/{KN_VimanavattuTherigatha_2010}");
		addSource("s0510m1.mul.xml", SourceType.Burmese2010, 25, $"{Burmese2010Mula}/{KN_Apadana1_2010}");
		addSource("s0510m2.mul.xml", SourceType.Burmese2010, 19, $"{Burmese2010Mula}/{KN_Apadana2Buddhavamsa_2010}");
		addSource("s0511m.mul.xml", SourceType.Burmese2010, 19, $"{Burmese2010Mula}/{KN_Apadana2Buddhavamsa_2010}");
		addSource("s0512m.mul.xml", SourceType.Burmese2010, 19, $"{Burmese2010Mula}/{KN_Apadana2Buddhavamsa_2010}");
		addSource("s0513m.mul.xml", SourceType.Burmese2010, 31, $"{Burmese2010Mula}/{KN_Jataka1_2010}");
		addSource("s0514m.mul.xml", SourceType.Burmese2010, 9, $"{Burmese2010Mula}/{KN_Jataka2_2010}");
		addSource("s0515m.mul.xml", SourceType.Burmese2010, 9, $"{Burmese2010Mula}/{KN_Mahaniddesa_2010}");
		addSource("s0516m.mul.xml", SourceType.Burmese2010, 9, $"{Burmese2010Mula}/{KN_Culaniddesa_2010}");
		addSource("s0517m.mul.xml", SourceType.Burmese2010, 13, $"{Burmese2010Mula}/{KN_Patisambhidamagga_2010}");
		addSource("s0519m.mul.xml", SourceType.Burmese2010, 11, $"{Burmese2010Mula}/{KN_NettiPetakopadesa_2010}");
		addSource("s0518m.nrf.xml", SourceType.Burmese2010, 19, $"{Burmese2010Mula}/{KN_Milindapanha_2010}");
		addSource("s0520m.nrf.xml", SourceType.Burmese2010, 11, $"{Burmese2010Mula}/{KN_NettiPetakopadesa_2010}");

		// --- Abhidhamma Pitaka ---
		addSource("abh01m.mul.xml", SourceType.Burmese2010, 23, $"{Burmese2010Mula}/{Abh_Dhammasangani_2010}", new[] { 138, 139 });
		addSource("abh02m.mul.xml", SourceType.Burmese2010, 15, $"{Burmese2010Mula}/{Abh_Vibhanga_2010}");
		// abh03m1 = Dhatukatha, abh03m2 = Puggalapannatti (both in combined PDF)
		addSource("abh03m1.mul.xml", SourceType.Burmese2010, 11, $"{Burmese2010Mula}/{Abh_DhatukathaPuggalapannatti_2010}");
		addSource("abh03m2.mul.xml", SourceType.Burmese2010, 11, $"{Burmese2010Mula}/{Abh_DhatukathaPuggalapannatti_2010}");
		addSource("abh03m3.mul.xml", SourceType.Burmese2010, 19, $"{Burmese2010Mula}/{Abh_Kathavatthu_2010}");
		addSource("abh03m4.mul.xml", SourceType.Burmese2010, 15, $"{Burmese2010Mula}/{Abh_Yamaka1_2010}");
		addSource("abh03m5.mul.xml", SourceType.Burmese2010, 15, $"{Burmese2010Mula}/{Abh_Yamaka2_2010}");
		addSource("abh03m6.mul.xml", SourceType.Burmese2010, 13, $"{Burmese2010Mula}/{Abh_Yamaka3_2010}");
		addSource("abh03m7.mul.xml", SourceType.Burmese2010, 35, $"{Burmese2010Mula}/{Abh_Patthana1_2010}", new[] { 284, 285 });
		addSource("abh03m8.mul.xml", SourceType.Burmese2010, 31, $"{Burmese2010Mula}/{Abh_Patthana2_2010}", new[] { 376, 377, 378, 379 });
		addSource("abh03m9.mul.xml", SourceType.Burmese2010, 13, $"{Burmese2010Mula}/{Abh_Patthana3_2010}");
		addSource("abh03m10.mul.xml", SourceType.Burmese2010, 13, $"{Burmese2010Mula}/{Abh_Patthana4_2010}");
		addSource("abh03m11.mul.xml", SourceType.Burmese2010, 11, $"{Burmese2010Mula}/{Abh_Patthana5_2010}", extraPagesAfter: new[] { 112, 112 });

		// =============================================
		// 2014-2016 Edition Mappings
		// =============================================
		// Start pages read from the print page numbers in the PDFs, near the beginning and the end of each volume
		// (#1255, 2026-12-23). These are scans of their own: the 1957 start and missing pages do not apply. Ten PDFs were repaired
		// that day with a placeholder for every page the scan lacks, so no row lists missing pages.
		// Until those copies are on SharePoint, pages after a missing one land ahead of the page asked for: by up to 66 pages
		// in the Milindapañha, 11 in Paṭṭhānapāḷi-5, and 3 or fewer in the rest.

		// --- Vinaya Pitaka ---
		addSource("vin01m.mul.xml", SourceType.Burmese2014, 12, $"{Burmese2014Vinaya}/{Vin_Parajika_1957}");
		addSource("vin02m1.mul.xml", SourceType.Burmese2014, 16, $"{Burmese2014Vinaya}/{Vin_Pacittiya_1957}");
		addSource("vin02m2.mul.xml", SourceType.Burmese2014, 14, $"{Burmese2014Vinaya}/{Vin_Mahavagga_1957}");
		addSource("vin02m3.mul.xml", SourceType.Burmese2014, 13, $"{Burmese2014Vinaya}/{Vin_Culavagga_1957}");
		addSource("vin02m4.mul.xml", SourceType.Burmese2014, 17, $"{Burmese2014Vinaya}/{Vin_Parivara_1957}");

		// --- Sutta Pitaka - Dīgha Nikāya ---
		addSource("s0101m.mul.xml", SourceType.Burmese2014, 19, $"{Burmese2014Sutta}/{DN_Silakkhandhavagga_1957}");
		addSource("s0102m.mul.xml", SourceType.Burmese2014, 31, $"{Burmese2014Sutta}/{DN_Mahavagga_1957}");
		addSource("s0103m.mul.xml", SourceType.Burmese2014, 10, $"{Burmese2014Sutta}/{DN_Pathikavagga_1957}");

		// --- Sutta Pitaka - Majjhima Nikāya ---
		addSource("s0201m.mul.xml", SourceType.Burmese2014, 3, $"{Burmese2014Sutta}/{MN_Mulapannasa_1957}");
		addSource("s0202m.mul.xml", SourceType.Burmese2014, 12, $"{Burmese2014Sutta}/{MN_Majjhimapannasa_1957}");
		addSource("s0203m.mul.xml", SourceType.Burmese2014, 3, $"{Burmese2014Sutta}/{MN_Uparipannasa_1957}");

		// --- Sutta Pitaka - Saṃyutta Nikāya ---
		addSource("s0301m.mul.xml", SourceType.Burmese2014, 38, $"{Burmese2014Sutta}/{SN_SagathaNidana_1957}");
		addSource("s0302m.mul.xml", SourceType.Burmese2014, 38, $"{Burmese2014Sutta}/{SN_SagathaNidana_1957}");
		addSource("s0303m.mul.xml", SourceType.Burmese2014, 21, $"{Burmese2014Sutta}/{SN_KhandhaSalayatana_1957}");
		addSource("s0304m.mul.xml", SourceType.Burmese2014, 21, $"{Burmese2014Sutta}/{SN_KhandhaSalayatana_1957}");
		addSource("s0305m.mul.xml", SourceType.Burmese2014, 21, $"{Burmese2014Sutta}/{SN_Mahavagga_1957}");

		// --- Sutta Pitaka - Aṅguttara Nikāya ---
		addSource("s0401m.mul.xml", SourceType.Burmese2014, 3, $"{Burmese2014Sutta}/{AN_EkakaCatukka_1957}");
		addSource("s0402m1.mul.xml", SourceType.Burmese2014, 3, $"{Burmese2014Sutta}/{AN_EkakaCatukka_1957}");
		addSource("s0402m2.mul.xml", SourceType.Burmese2014, 3, $"{Burmese2014Sutta}/{AN_EkakaCatukka_1957}");
		addSource("s0402m3.mul.xml", SourceType.Burmese2014, 3, $"{Burmese2014Sutta}/{AN_EkakaCatukka_1957}");
		addSource("s0403m1.mul.xml", SourceType.Burmese2014, 3, $"{Burmese2014Sutta}/{AN_PancakaSattaka_1957}");
		addSource("s0403m2.mul.xml", SourceType.Burmese2014, 3, $"{Burmese2014Sutta}/{AN_PancakaSattaka_1957}");
		addSource("s0403m3.mul.xml", SourceType.Burmese2014, 3, $"{Burmese2014Sutta}/{AN_PancakaSattaka_1957}");
		addSource("s0404m1.mul.xml", SourceType.Burmese2014, 22, $"{Burmese2014Sutta}/{AN_AtthakaEkadasaka_1957}");
		addSource("s0404m2.mul.xml", SourceType.Burmese2014, 22, $"{Burmese2014Sutta}/{AN_AtthakaEkadasaka_1957}");
		addSource("s0404m3.mul.xml", SourceType.Burmese2014, 22, $"{Burmese2014Sutta}/{AN_AtthakaEkadasaka_1957}");
		addSource("s0404m4.mul.xml", SourceType.Burmese2014, 22, $"{Burmese2014Sutta}/{AN_AtthakaEkadasaka_1957}");

		// --- Sutta Pitaka - Khuddaka Nikāya ---
		addSource("s0501m.mul.xml", SourceType.Burmese2014, 25, $"{Burmese2014Sutta}/{KN_KhuddakaSuttanipata_1957}");
		addSource("s0502m.mul.xml", SourceType.Burmese2014, 25, $"{Burmese2014Sutta}/{KN_KhuddakaSuttanipata_1957}");
		addSource("s0503m.mul.xml", SourceType.Burmese2014, 25, $"{Burmese2014Sutta}/{KN_KhuddakaSuttanipata_1957}");
		addSource("s0504m.mul.xml", SourceType.Burmese2014, 25, $"{Burmese2014Sutta}/{KN_KhuddakaSuttanipata_1957}");
		addSource("s0505m.mul.xml", SourceType.Burmese2014, 25, $"{Burmese2014Sutta}/{KN_KhuddakaSuttanipata_1957}");
		addSource("s0506m.mul.xml", SourceType.Burmese2014, 17, $"{Burmese2014Sutta}/{KN_VimanavattuTherigatha_1957}");
		addSource("s0507m.mul.xml", SourceType.Burmese2014, 17, $"{Burmese2014Sutta}/{KN_VimanavattuTherigatha_1957}");
		addSource("s0508m.mul.xml", SourceType.Burmese2014, 17, $"{Burmese2014Sutta}/{KN_VimanavattuTherigatha_1957}");
		addSource("s0509m.mul.xml", SourceType.Burmese2014, 17, $"{Burmese2014Sutta}/{KN_VimanavattuTherigatha_1957}");
		addSource("s0510m1.mul.xml", SourceType.Burmese2014, 21, $"{Burmese2014Sutta}/{KN_Apadana1_1957}");
		addSource("s0510m2.mul.xml", SourceType.Burmese2014, 17, $"{Burmese2014Sutta}/{KN_Apadana2Buddhavamsa_1957}");
		addSource("s0511m.mul.xml", SourceType.Burmese2014, 17, $"{Burmese2014Sutta}/{KN_Apadana2Buddhavamsa_1957}");
		addSource("s0512m.mul.xml", SourceType.Burmese2014, 17, $"{Burmese2014Sutta}/{KN_Apadana2Buddhavamsa_1957}");
		addSource("s0513m.mul.xml", SourceType.Burmese2014, 27, $"{Burmese2014Sutta}/{KN_Jataka1_1957}");
		addSource("s0514m.mul.xml", SourceType.Burmese2014, 3, $"{Burmese2014Sutta}/{KN_Jataka2_1957}");
		addSource("s0515m.mul.xml", SourceType.Burmese2014, 3, $"{Burmese2014Sutta}/{KN_Mahaniddesa_1957}");
		addSource("s0516m.mul.xml", SourceType.Burmese2014, 5, $"{Burmese2014Sutta}/{KN_Culaniddesa_1957}");
		addSource("s0517m.mul.xml", SourceType.Burmese2014, 10, $"{Burmese2014Sutta}/{KN_Patisambhidamagga_1957}");
		addSource("s0519m.mul.xml", SourceType.Burmese2014, 6, $"{Burmese2014Sutta}/{KN_NettiPetakopadesa_1957}");
		// This scan lacks most of the front matter; print pages 4-9 and 40-99 are placeholders, and its index is out of order (2026-12-23).
		addSource("s0518m.nrf.xml", SourceType.Burmese2014, 2, $"{Burmese2014Sutta}/{KN_Milindapanha_1957}");
		addSource("s0520m.nrf.xml", SourceType.Burmese2014, 6, $"{Burmese2014Sutta}/{KN_NettiPetakopadesa_1957}");

		// --- Abhidhamma Pitaka ---
		addSource("abh01m.mul.xml", SourceType.Burmese2014, 19, $"{Burmese2014Abhidhamma}/{Abh_Dhammasangani_1957}");
		addSource("abh02m.mul.xml", SourceType.Burmese2014, 11, $"{Burmese2014Abhidhamma}/{Abh_Vibhanga_1957}");
		addSource("abh03m1.mul.xml", SourceType.Burmese2014, 3, $"{Burmese2014Abhidhamma}/{Abh_DhatukathaPuggalapannatti_1957}");
		addSource("abh03m2.mul.xml", SourceType.Burmese2014, 3, $"{Burmese2014Abhidhamma}/{Abh_DhatukathaPuggalapannatti_1957}");
		addSource("abh03m3.mul.xml", SourceType.Burmese2014, 14, $"{Burmese2014Abhidhamma}/{Abh_Kathavatthu_1957}");
		addSource("abh03m4.mul.xml", SourceType.Burmese2014, 13, $"{Burmese2014Abhidhamma}/{Abh_Yamaka1_1957}");
		addSource("abh03m5.mul.xml", SourceType.Burmese2014, 13, $"{Burmese2014Abhidhamma}/{Abh_Yamaka2_1957}");
		addSource("abh03m6.mul.xml", SourceType.Burmese2014, 11, $"{Burmese2014Abhidhamma}/{Abh_Yamaka3_1957}");
		addSource("abh03m7.mul.xml", SourceType.Burmese2014, 32, $"{Burmese2014Abhidhamma}/{Abh_Patthana1_1957}");
		addSource("abh03m8.mul.xml", SourceType.Burmese2014, 29, $"{Burmese2014Abhidhamma}/{Abh_Patthana2_1957}");
		addSource("abh03m9.mul.xml", SourceType.Burmese2014, 4, $"{Burmese2014Abhidhamma}/{Abh_Patthana3_1957}");
		addSource("abh03m10.mul.xml", SourceType.Burmese2014, 11, $"{Burmese2014Abhidhamma}/{Abh_Patthana4_1957}");
		addSource("abh03m11.mul.xml", SourceType.Burmese2014, 5, $"{Burmese2014Abhidhamma}/{Abh_Patthana5_1957}");

		// =============================================
		// 1957 Atthakatha (Commentary) Mappings
		// =============================================

		// --- Vinaya Atthakatha ---
		addSource("vin01a.att.xml", SourceType.Burmese1957, 15, $"{Burmese1957Atthakatha}/{Att_Vin_Parajika1_1957}", new[] { 258, 259 }, extraPagesAfter: new[] { 135, 135 });
		addVolume("vin01a.att.xml", SourceType.Burmese1957, 2, 6, $"{Burmese1957Atthakatha}/{Att_Vin_Parajika2_1957}");
		addSource("vin02a1.att.xml", SourceType.Burmese1957, 11, $"{Burmese1957Atthakatha}/{Att_Vin_Pacittiyadi_1957}");
		addSource("vin02a2.att.xml", SourceType.Burmese1957, 10, $"{Burmese1957Atthakatha}/{Att_Vin_Pacittiyadi_1957}"); // the Mahāvagga-aṭṭhakathā continues vin02a1 in the Pācityādi volume: its title page (print 233) is PDF 242; the scan lacks the blank print 232 between the two books
		addSource("vin02a3.att.xml", SourceType.Burmese1957, 12, $"{Burmese1957Atthakatha}/{Att_Vin_Culavagga_1957}");
		addSource("vin02a4.att.xml", SourceType.Burmese1957, 12, $"{Burmese1957Atthakatha}/{Att_Vin_Culavagga_1957}");

		// --- DN Atthakatha ---
		addSource("s0101a.att.xml", SourceType.Burmese1957, 16, $"{Burmese1957Atthakatha}/{Att_DN_Silakkhandhavagga_1957}");
		addSource("s0102a.att.xml", SourceType.Burmese1957, 9, $"{Burmese1957Atthakatha}/{Att_DN_Mahavagga_1957}");
		addSource("s0103a.att.xml", SourceType.Burmese1957, 9, $"{Burmese1957Atthakatha}/{Att_DN_Pathikavagga_1957}");
		// Print 1 is PDF 10: the page numbers in the PDF's text layer give the same offset on all 273 pages that have a
		// readable one, to the end of the book (2026-12-22).
		addSource("s0103a.att.xml", SourceType.Burmese2024, 10, $"{Burmese2024Atthakatha}/{Att_DN_Pathikavagga_1957}");

		// --- MN Atthakatha ---
		addSource("s0201a.att.xml", SourceType.Burmese1957, 16, $"{Burmese1957Atthakatha}/{Att_MN_Mulapannasa1_1957}");
		addVolume("s0201a.att.xml", SourceType.Burmese1957, 2, 4, $"{Burmese1957Atthakatha}/{Att_MN_Mulapannasa2_1957}");
		addSource("s0202a.att.xml", SourceType.Burmese1957, 6, $"{Burmese1957Atthakatha}/{Att_MN_Majjhimapannasa_1957}");
		addSource("s0203a.att.xml", SourceType.Burmese1957, 6, $"{Burmese1957Atthakatha}/{Att_MN_Uparipannasa_1957}", new[] { 64, 65, 142, 143 });

		// --- SN Atthakatha ---
		addSource("s0301a.att.xml", SourceType.Burmese1957, 24, $"{Burmese1957Atthakatha}/{Att_SN_Sagathavagga_1957}");
		addSource("s0302a.att.xml", SourceType.Burmese1957, 18, $"{Burmese1957Atthakatha}/{Att_SN_NidanaKhandha_1957}");
		addSource("s0303a.att.xml", SourceType.Burmese1957, 17, $"{Burmese1957Atthakatha}/{Att_SN_NidanaKhandha_1957}"); // the Khandhavagga-aṭṭhakathā starts at print 229 at PDF 245; the scan lacks the blank print 228 between the two books
		addSource("s0304a.att.xml", SourceType.Burmese1957, 23, $"{Burmese1957Atthakatha}/{Att_SN_SalayatanaMaha_1957}");
		addSource("s0305a.att.xml", SourceType.Burmese1957, 23, $"{Burmese1957Atthakatha}/{Att_SN_SalayatanaMaha_1957}");

		// --- AN Atthakatha ---
		addSource("s0401a.att.xml", SourceType.Burmese1957, 16, $"{Burmese1957Atthakatha}/{Att_AN_Ekakanipata_1957}");
		addSource("s0402a.att.xml", SourceType.Burmese1957, 19, $"{Burmese1957Atthakatha}/{Att_AN_DukaTikaCatukka_1957}", new[] { 68, 248 });
		addSource("s0403a.att.xml", SourceType.Burmese1957, 27, $"{Burmese1957Atthakatha}/{Att_AN_Pancakanipata_1957}", new[] { 86, 144 });
		addSource("s0404a.att.xml", SourceType.Burmese1957, 27, $"{Burmese1957Atthakatha}/{Att_AN_Pancakanipata_1957}", new[] { 86, 144, 192, 256, 286, 342 });

		// --- KN Atthakatha ---
		addSource("s0501a.att.xml", SourceType.Burmese1957, 17, $"{Burmese1957Atthakatha}/{Att_KN_Khuddakapatha_1957}");
		addSource("s0502a.att.xml", SourceType.Burmese1957, 8, $"{Burmese1957Atthakatha}/{Att_KN_Dhammapada1_1957}");
		addVolume("s0502a.att.xml", SourceType.Burmese1957, 2, 13, $"{Burmese1957Atthakatha}/{Att_KN_Dhammapada2_1957}");
		addSource("s0503a.att.xml", SourceType.Burmese1957, 7, $"{Burmese1957Atthakatha}/{Att_KN_Udana_1957}");
		addSource("s0504a.att.xml", SourceType.Burmese1957, 8, $"{Burmese1957Atthakatha}/{Att_KN_Itivuttaka_1957}");
		addSource("s0505a.att.xml", SourceType.Burmese1957, 4, $"{Burmese1957Atthakatha}/{Att_KN_Suttanipata1_1957}", new[] { 176, 177 });
		addVolume("s0505a.att.xml", SourceType.Burmese1957, 2, 6, $"{Burmese1957Atthakatha}/{Att_KN_Suttanipata2_1957}");
		addSource("s0506a.att.xml", SourceType.Burmese1957, 7, $"{Burmese1957Atthakatha}/{Att_KN_Vimanavatthu_1957}");
		addSource("s0507a.att.xml", SourceType.Burmese1957, 6, $"{Burmese1957Atthakatha}/{Att_KN_Petavatthu_1957}", extraPagesAfter: new[] { 195 });
		addSource("s0508a1.att.xml", SourceType.Burmese1957, 11, $"{Burmese1957Atthakatha}/{Att_KN_Theragatha1_1957}");
		addSource("s0508a2.att.xml", SourceType.Burmese1957, 7, $"{Burmese1957Atthakatha}/{Att_KN_Theragatha2_1957}");
		addSource("s0509a.att.xml", SourceType.Burmese1957, 7, $"{Burmese1957Atthakatha}/{Att_KN_Therigatha_1957}");
		addSource("s0510a.att.xml", SourceType.Burmese1957, 4, $"{Burmese1957Atthakatha}/{Att_KN_Apadana1_1957}", new[] { 190, 191 });
		addVolume("s0510a.att.xml", SourceType.Burmese1957, 2, 13, $"{Burmese1957Atthakatha}/{Att_KN_Apadana2_1957}");
		addSource("s0511a.att.xml", SourceType.Burmese1957, 5, $"{Burmese1957Atthakatha}/{Att_KN_Buddhavamsa_1957}");
		addSource("s0512a.att.xml", SourceType.Burmese1957, 5, $"{Burmese1957Atthakatha}/{Att_KN_Cariyapitaka_1957}", new[] { 278, 279, 280, 281, 282, 283, 284, 285 });
		addSource("s0513a1.att.xml", SourceType.Burmese1957, 10, $"{Burmese1957Atthakatha}/{Att_KN_Jataka1_1957}");
		addSource("s0513a2.att.xml", SourceType.Burmese1957, 10, $"{Burmese1957Atthakatha}/{Att_KN_Jataka2_1957}");
		addSource("s0513a3.att.xml", SourceType.Burmese1957, 10, $"{Burmese1957Atthakatha}/{Att_KN_Jataka3_1957}", extraPagesAfter: new[] { 407, 407 });
		addSource("s0513a4.att.xml", SourceType.Burmese1957, 7, $"{Burmese1957Atthakatha}/{Att_KN_Jataka4_1957}", extraPagesAfter: new[] { 231, 231 });
		// s0513a4 runs from the end of volume 4 into volume 5, whose first 113 pages it holds; s0514a1 holds the rest.
		// The scan lacks print 5.76-5.77, which carry text.
		addVolume("s0513a4.att.xml", SourceType.Burmese1957, 5, 5, $"{Burmese1957Atthakatha}/{Att_KN_Jataka5_1957}", new[] { 76, 77 });
		addSource("s0514a1.att.xml", SourceType.Burmese1957, 3, $"{Burmese1957Atthakatha}/{Att_KN_Jataka5_1957}");
		addSource("s0514a2.att.xml", SourceType.Burmese1957, 4, $"{Burmese1957Atthakatha}/{Att_KN_Jataka6_1957}", new[] { 38, 118 });
		addSource("s0514a3.att.xml", SourceType.Burmese1957, 4, $"{Burmese1957Atthakatha}/{Att_KN_Jataka7_1957}", new[] { 2, 3, 150 });
		addSource("s0515a.att.xml", SourceType.Burmese1957, 4, $"{Burmese1957Atthakatha}/{Att_KN_Mahaniddesa_1957}", new[] { 366, 367, 368, 369 });
		addSource("s0516a.att.xml", SourceType.Burmese1957, 5, $"{Burmese1957Atthakatha}/{Att_KN_CulaniddesaNetti_1957}");
		addSource("s0517a.att.xml", SourceType.Burmese1957, 6, $"{Burmese1957Atthakatha}/{Att_KN_Patisambhida1_1957}");
		addVolume("s0517a.att.xml", SourceType.Burmese1957, 2, 7, $"{Burmese1957Atthakatha}/{Att_KN_Patisambhida2_1957}", new[] { 90, 91 }); // 90-91 carry text
		addSource("s0519a.att.xml", SourceType.Burmese1957, 181, $"{Burmese1957Atthakatha}/{Att_KN_CulaniddesaNetti_1957}", new[] { 236, 237 });

		// --- Abhidhamma Atthakatha ---
		addSource("abh01a.att.xml", SourceType.Burmese1957, 14, $"{Burmese1957Atthakatha}/{Att_Abh_Dhammasangani_1957}");
		addSource("abh02a.att.xml", SourceType.Burmese1957, 9, $"{Burmese1957Atthakatha}/{Att_Abh_Vibhanga_1957}");
		addSource("abh03a.att.xml", SourceType.Burmese1957, 13, $"{Burmese1957Atthakatha}/{Att_Abh_Pancappakarana_1957}", new[] { 24 });

		// =============================================
		// 2024-2025 Atthakatha (Commentary) Mappings
		// =============================================
		// The start pages come from the page numbers in each PDF's text layer (2026-12-22, #1255). Each start holds to the
		// end of the book's text, so no row needs missing or extra pages. All but 6 single pages match the same page of
		// the XML, except in volume 1 of vin01a, where the XML's own markers come up to a page or so late from print 125 to
		// 337. The PDF is right there: its print 154 begins with the words the 1957 scan's does. s0103a is with its 1957 row
		// above.

		// --- Vinaya Atthakatha ---
		addSource("vin01a.att.xml", SourceType.Burmese2024, 15, $"{Burmese2024Atthakatha}/{Att_Vin_Parajika1_1957}");
		addVolume("vin01a.att.xml", SourceType.Burmese2024, 2, 7, $"{Burmese2024Atthakatha}/{Att_Vin_Parajika2_1957}");
		addSource("vin02a1.att.xml", SourceType.Burmese2024, 11, $"{Burmese2024Atthakatha}/{Att_Vin_Pacittiyadi_1957}");
		addSource("vin02a2.att.xml", SourceType.Burmese2024, 11, $"{Burmese2024Atthakatha}/{Att_Vin_Pacittiyadi_1957}");
		addSource("vin02a3.att.xml", SourceType.Burmese2024, 11, $"{Burmese2024Atthakatha}/{Att_Vin_Culavagga_1957}");
		addSource("vin02a4.att.xml", SourceType.Burmese2024, 11, $"{Burmese2024Atthakatha}/{Att_Vin_Culavagga_1957}");

		// --- DN Atthakatha ---
		addSource("s0101a.att.xml", SourceType.Burmese2024, 17, $"{Burmese2024Atthakatha}/{Att_DN_Silakkhandhavagga_1957}");
		addSource("s0102a.att.xml", SourceType.Burmese2024, 9, $"{Burmese2024Atthakatha}/{Att_DN_Mahavagga_1957}");

		// --- MN Atthakatha ---
		addSource("s0201a.att.xml", SourceType.Burmese2024, 16, $"{Burmese2024Atthakatha}/{Att_MN_Mulapannasa1_1957}");
		addVolume("s0201a.att.xml", SourceType.Burmese2024, 2, 5, $"{Burmese2024Atthakatha}/{Att_MN_Mulapannasa2_1957}");
		addSource("s0202a.att.xml", SourceType.Burmese2024, 7, $"{Burmese2024Atthakatha}/{Att_MN_Majjhimapannasa_1957}");
		addSource("s0203a.att.xml", SourceType.Burmese2024, 6, $"{Burmese2024Atthakatha}/{Att_MN_Uparipannasa_1957}");

		// --- SN Atthakatha ---
		addSource("s0301a.att.xml", SourceType.Burmese2024, 25, $"{Burmese2024Atthakatha}/{Att_SN_Sagathavagga_1957}");
		addSource("s0302a.att.xml", SourceType.Burmese2024, 19, $"{Burmese2024Atthakatha}/{Att_SN_NidanaKhandha_1957}");
		addSource("s0303a.att.xml", SourceType.Burmese2024, 19, $"{Burmese2024Atthakatha}/{Att_SN_NidanaKhandha_1957}");
		addSource("s0304a.att.xml", SourceType.Burmese2024, 23, $"{Burmese2024Atthakatha}/{Att_SN_SalayatanaMaha_1957}");
		addSource("s0305a.att.xml", SourceType.Burmese2024, 23, $"{Burmese2024Atthakatha}/{Att_SN_SalayatanaMaha_1957}");

		// --- AN Atthakatha ---
		addSource("s0401a.att.xml", SourceType.Burmese2024, 17, $"{Burmese2024Atthakatha}/{Att_AN_Ekakanipata_1957}");
		addSource("s0402a.att.xml", SourceType.Burmese2024, 19, $"{Burmese2024Atthakatha}/{Att_AN_DukaTikaCatukka_1957}");
		addSource("s0403a.att.xml", SourceType.Burmese2024, 27, $"{Burmese2024Atthakatha}/{Att_AN_Pancakanipata_1957}");
		addSource("s0404a.att.xml", SourceType.Burmese2024, 27, $"{Burmese2024Atthakatha}/{Att_AN_Pancakanipata_1957}");

		// --- KN Atthakatha ---
		addSource("s0501a.att.xml", SourceType.Burmese2024, 17, $"{Burmese2024Atthakatha}/{Att_KN_Khuddakapatha_1957}");
		addSource("s0502a.att.xml", SourceType.Burmese2024, 8, $"{Burmese2024Atthakatha}/{Att_KN_Dhammapada1_1957}");
		addVolume("s0502a.att.xml", SourceType.Burmese2024, 2, 13, $"{Burmese2024Atthakatha}/{Att_KN_Dhammapada2_1957}");
		addSource("s0503a.att.xml", SourceType.Burmese2024, 7, $"{Burmese2024Atthakatha}/{Att_KN_Udana_1957}");
		addSource("s0504a.att.xml", SourceType.Burmese2024, 8, $"{Burmese2024Atthakatha}/{Att_KN_Itivuttaka_1957}");
		addSource("s0505a.att.xml", SourceType.Burmese2024, 5, $"{Burmese2024Atthakatha}/{Att_KN_Suttanipata1_1957}");
		addVolume("s0505a.att.xml", SourceType.Burmese2024, 2, 7, $"{Burmese2024Atthakatha}/{Att_KN_Suttanipata2_1957}");
		addSource("s0506a.att.xml", SourceType.Burmese2024, 7, $"{Burmese2024Atthakatha}/{Att_KN_Vimanavatthu_1957}");
		addSource("s0507a.att.xml", SourceType.Burmese2024, 6, $"{Burmese2024Atthakatha}/{Att_KN_Petavatthu_1957}");
		addSource("s0508a1.att.xml", SourceType.Burmese2024, 11, $"{Burmese2024Atthakatha}/{Att_KN_Theragatha1_1957}");
		addSource("s0508a2.att.xml", SourceType.Burmese2024, 7, $"{Burmese2024Atthakatha}/{Att_KN_Theragatha2_1957}");
		addSource("s0509a.att.xml", SourceType.Burmese2024, 7, $"{Burmese2024Atthakatha}/{Att_KN_Therigatha_1957}");
		addSource("s0510a.att.xml", SourceType.Burmese2024, 4, $"{Burmese2024Atthakatha}/{Att_KN_Apadana1_1957}");
		addVolume("s0510a.att.xml", SourceType.Burmese2024, 2, 13, $"{Burmese2024Atthakatha}/{Att_KN_Apadana2_1957}");
		addSource("s0511a.att.xml", SourceType.Burmese2024, 5, $"{Burmese2024Atthakatha}/{Att_KN_Buddhavamsa_1957}");
		addSource("s0512a.att.xml", SourceType.Burmese2024, 5, $"{Burmese2024Atthakatha}/{Att_KN_Cariyapitaka_1957}");
		addSource("s0513a1.att.xml", SourceType.Burmese2024, 10, $"{Burmese2024Atthakatha}/{Att_KN_Jataka1_1957}");
		addSource("s0513a2.att.xml", SourceType.Burmese2024, 10, $"{Burmese2024Atthakatha}/{Att_KN_Jataka2_1957}");
		addSource("s0513a3.att.xml", SourceType.Burmese2024, 11, $"{Burmese2024Atthakatha}/{Att_KN_Jataka3_1957}");
		addSource("s0513a4.att.xml", SourceType.Burmese2024, 7, $"{Burmese2024Atthakatha}/{Att_KN_Jataka4_1957}");
		addVolume("s0513a4.att.xml", SourceType.Burmese2024, 5, 5, $"{Burmese2024Atthakatha}/{Att_KN_Jataka5_1957}");
		addSource("s0514a1.att.xml", SourceType.Burmese2024, 5, $"{Burmese2024Atthakatha}/{Att_KN_Jataka5_1957}");
		addSource("s0514a2.att.xml", SourceType.Burmese2024, 4, $"{Burmese2024Atthakatha}/{Att_KN_Jataka6_1957}");
		addSource("s0514a3.att.xml", SourceType.Burmese2024, 4, $"{Burmese2024Atthakatha}/{Att_KN_Jataka7_1957}");
		addSource("s0515a.att.xml", SourceType.Burmese2024, 4, $"{Burmese2024Atthakatha}/{Att_KN_Mahaniddesa_1957}");
		addSource("s0516a.att.xml", SourceType.Burmese2024, 5, $"{Burmese2024Atthakatha}/{Att_KN_CulaniddesaNetti_1957}");
		addSource("s0517a.att.xml", SourceType.Burmese2024, 7, $"{Burmese2024Atthakatha}/{Att_KN_Patisambhida1_1957}");
		addVolume("s0517a.att.xml", SourceType.Burmese2024, 2, 7, $"{Burmese2024Atthakatha}/{Att_KN_Patisambhida2_1957}");
		addSource("s0519a.att.xml", SourceType.Burmese2024, 183, $"{Burmese2024Atthakatha}/{Att_KN_CulaniddesaNetti_1957}");

		// --- Abhidhamma Atthakatha ---
		addSource("abh01a.att.xml", SourceType.Burmese2024, 15, $"{Burmese2024Atthakatha}/{Att_Abh_Dhammasangani_1957}");
		addSource("abh02a.att.xml", SourceType.Burmese2024, 9, $"{Burmese2024Atthakatha}/{Att_Abh_Vibhanga_1957}");
		addSource("abh03a.att.xml", SourceType.Burmese2024, 13, $"{Burmese2024Atthakatha}/{Att_Abh_Pancappakarana_1957}");

		// --- In the Atthakatha folder here, in the Tika folder in 1957 ---
		addSource("vin04t.nrf.xml", SourceType.Burmese2024, 19, $"{Burmese2024Atthakatha}/{Tik_Vin_Kankhavitarani_1957}");
		addSource("vin05t.nrf.xml", SourceType.Burmese2024, 5, $"{Burmese2024Atthakatha}/{Tik_Vin_Vinayasangaha_1957}");

		// --- Visuddhimagga (its 1957 PDF is in the Anya folder) ---
		addSource("e0101n.mul.xml", SourceType.Burmese2024, 7, $"{Burmese2024Atthakatha}/{Att_Visuddhimagga1_2024}");
		addSource("e0102n.mul.xml", SourceType.Burmese2024, 7, $"{Burmese2024Atthakatha}/{Att_Visuddhimagga2_2024}");

		// =============================================
		// 1957 Tika (Sub-Commentary) Mappings
		// =============================================

		// --- DN Tika ---
		addSource("s0101t.tik.xml", SourceType.Burmese1957, 18, $"{Burmese1957Tika}/{Tik_DN_Silakkhandhavagga_1957}");
		addSource("s0102t.tik.xml", SourceType.Burmese1957, 10, $"{Burmese1957Tika}/{Tik_DN_Mahavagga_1957}");
		addSource("s0103t.tik.xml", SourceType.Burmese1957, 9, $"{Burmese1957Tika}/{Tik_DN_Pathikavagga_1957}");

		// --- MN Tika ---
		addSource("s0201t.tik.xml", SourceType.Burmese1957, 16, $"{Burmese1957Tika}/{Tik_MN_Mulapannasa1_1957}");
		addVolume("s0201t.tik.xml", SourceType.Burmese1957, 2, 6, $"{Burmese1957Tika}/{Tik_MN_Mulapannasa2_1957}");
		// Note: s0202t and s0203t are combined in one PDF. The scan lacks the blank print 210 between them.
		addSource("s0202t.tik.xml", SourceType.Burmese1957, 9, $"{Burmese1957Tika}/{Tik_MN_MajjhimaUpari_1957}");
		addSource("s0203t.tik.xml", SourceType.Burmese1957, 8, $"{Burmese1957Tika}/{Tik_MN_MajjhimaUpari_1957}");

		// --- SN Tika ---
		// Note: 5 XML files map to 2 PDF volumes
		addSource("s0301t.tik.xml", SourceType.Burmese1957, 22, $"{Burmese1957Tika}/{Tik_SN_Samyutta1_1957}");
		// The scan lacks the blank print 280 and 392 between books, so the books after each gap start one page lower.
		addSource("s0302t.tik.xml", SourceType.Burmese1957, 36, $"{Burmese1957Tika}/{Tik_SN_Samyutta2_1957}");
		addSource("s0303t.tik.xml", SourceType.Burmese1957, 36, $"{Burmese1957Tika}/{Tik_SN_Samyutta2_1957}");
		addSource("s0304t.tik.xml", SourceType.Burmese1957, 35, $"{Burmese1957Tika}/{Tik_SN_Samyutta2_1957}");
		addSource("s0305t.tik.xml", SourceType.Burmese1957, 34, $"{Burmese1957Tika}/{Tik_SN_Samyutta2_1957}");

		// --- AN Tika ---
		addSource("s0401t.tik.xml", SourceType.Burmese1957, 16, $"{Burmese1957Tika}/{Tik_AN_Ekakanipata_1957}");
		addSource("s0402t.tik.xml", SourceType.Burmese1957, 17, $"{Burmese1957Tika}/{Tik_AN_DukaTikaCatukka_1957}");
		addSource("s0403t.tik.xml", SourceType.Burmese1957, 19, $"{Burmese1957Tika}/{Tik_AN_Pancakanipata_1957}", new[] { 148 });
		addSource("s0404t.tik.xml", SourceType.Burmese1957, 18, $"{Burmese1957Tika}/{Tik_AN_Pancakanipata_1957}", new[] { 266 });

		// --- KN Tika ---
		addSource("s0519t.tik.xml", SourceType.Burmese1957, 7, $"{Burmese1957Tika}/{Tik_KN_Netti_1957}");
		addSource("s0501t.nrf.xml", SourceType.Burmese1957, 166, $"{Burmese1957Tika}/{Tik_KN_Netti_1957}");

		// --- Vinaya Tika (Saratthadipani) ---
		addSource("vin01t1.tik.xml", SourceType.Burmese1957, 14, $"{Burmese1957Tika}/{Tik_Vin_Saratthadipani1_1957}");
		addSource("vin01t2.tik.xml", SourceType.Burmese1957, 9, $"{Burmese1957Tika}/{Tik_Vin_Saratthadipani2_1957}");
		addSource("vin02t.tik.xml", SourceType.Burmese1957, 21, $"{Burmese1957Tika}/{Tik_Vin_Saratthadipani3_1957}", new[] { 130, 364 });

		// --- Abhidhamma Tika ---
		addSource("abh01t.tik.xml", SourceType.Burmese1957, 16, $"{Burmese1957Tika}/{Tik_Abh_Dhammasangani_1957}");
		addSource("abh02t.tik.xml", SourceType.Burmese1957, 9, $"{Burmese1957Tika}/{Tik_Abh_Vibhanga_1957}");
		// abh02t's second text, the Vibhaṅga-anuṭīkā (div abh2a), numbers its pages from 1 again (#1205). The original
		// scan holds its print 2-3 twice, at PDF 265-266 and 267-268; the repaired copy (2026-12-06) drops the repeat.
		addDivision("abh02t.tik.xml", SourceType.Burmese1957, "abh2a", 264, extraPagesAfter: new[] { 3, 3 });
		addDivisionSourceVersions("abh02t.tik.xml", SourceType.Burmese1957, "abh2a", "l5Sldb6kUSnwmD6RVtJiWj6oidk=");
		addDivisionVersion("abh02t.tik.xml", SourceType.Burmese1957, "abh2a", new[] { "ubEpFTBoHU6S1R4pP1WKmeeh8Rs=" }, 264);
		addSource("abh03t.tik.xml", SourceType.Burmese1957, 20, $"{Burmese1957Tika}/{Tik_Abh_Pancappakarana_1957}", new[] { 46 });

		// --- Ṭīkā-folder books first mapped 2026-11-10 ---
		// A start page of 1 means "not yet measured", not "starts on page 1"; each is being found by hand.
		// The missing pages are the isolated gaps in each book's Myanmar page markers, seeded as in #540.
		// Not yet handled:
		//  - Four scans put two printed pages on each PDF page and need splitting into one printed page per
		//    PDF page (#1167): abh06t, abh07t, vin08t and vin12t. Their start page is the PDF page with
		//    print 1 (the right half of PDF 7, 11, 4 and 12; PDF 6 in vin08t's volume 2), so print 1 opens right, but PdfPageFor counts
		//    one printed page per PDF page, so every later page opens twice as far past the start page as
		//    it should. vin11t's two PDFs were split this way on SharePoint on 2026-11-14, so they map normally.
		//  - abh06t holds four texts, each numbered from 1 (pages 1-186, 1-160, 1-100, 1-34), in the divs
		//    abh06t_1 to abh06t_4 (#1205); the later three are mapped below, on the split copy.
		addSource("abh04t.nrf.xml", SourceType.Burmese1957, 239, $"{Burmese1957Tika}/{Tik_Abh_Dhammasangani_1957}");
		addSource("abh05t.nrf.xml", SourceType.Burmese1957, 287, $"{Burmese1957Tika}/{Tik_Abh_Pancappakarana_1957}", new[] { 34, 56, 158 });
		addSource("abh06t.nrf.xml", SourceType.Burmese1957, 7, $"{Burmese1957Tika}/{Tik_Abh_Abhidhammavatara_1957}"); // two pages per PDF page (#1167)
		addSource("abh07t.nrf.xml", SourceType.Burmese1957, 11, $"{Burmese1957Tika}/{Tik_Abh_AbhidhammatthaSangaha_1957}"); // two pages per PDF page (#1167)
		addSource("abh08t.nrf.xml", SourceType.Burmese1957, 10, $"{Burmese1957Tika}/{Tik_Abh_AbhidhammavataraTika1_1957}");
		addVolume("abh08t.nrf.xml", SourceType.Burmese1957, 2, 6, $"{Burmese1957Tika}/{Tik_Abh_AbhidhammavataraTika2_1957}"); // volumes 0 and 1 are both in the first PDF
		addSource("abh09t.nrf.xml", SourceType.Burmese1957, 16, $"{Burmese1957Tika}/{Tik_Abh_Mohavicchedani_1957}", new[] { 388, 389 }, extraPagesAfter: new[] { 87, 87 });
		// abh09t holds the Abhidhammamātikāpāḷi (div abh09t_1, pages 1-95) and then the Mohavicchedanī (abh09t_2,
		// pages 1-488). The 1957 scan holds only the Mohavicchedanī, which the mapping above fits. (#1205)
		addDivisionWithoutScan("abh09t.nrf.xml", SourceType.Burmese1957, "abh09t_1");
		addDivisionUsingBookMapping("abh09t.nrf.xml", SourceType.Burmese1957, "abh09t_2");
		addSource("s0104t.nrf.xml", SourceType.Burmese1957, 5, $"{Burmese1957Tika}/{Tik_DN_SilakkhandhaAbhinava1_1957}");
		addSource("s0105t.nrf.xml", SourceType.Burmese1957, 8, $"{Burmese1957Tika}/{Tik_DN_SilakkhandhaAbhinava2_1957}");
		// The pātimokkha texts end at print 81 and the Kaṅkhāvitaraṇī starts at 83; the scan lacks the blank print 82.
		addSource("vin04t.nrf.xml", SourceType.Burmese1957, 19, $"{Burmese1957Tika}/{Tik_Vin_Kankhavitarani_1957}", new[] { 82 });
		// Print 203 is not missing: the scan has it as its last page (PDF 484), after the back cover. It stays in
		// the missing list, which keeps the pages after it in place, and the override opens it.
		addSource("vin05t.nrf.xml", SourceType.Burmese1957, 6, $"{Burmese1957Tika}/{Tik_Vin_Vinayasangaha_1957}", new[] { 203, 204, 206, 210, 212 }, extraPagesAfter: new[] { 111, 111, 111, 111, 111, 111, 111, 111, 111, 111, 202, 205, 209, 211 },
			pageOverrides: new() { [203] = 484 });
		addSource("vin06t.nrf.xml", SourceType.Burmese1957, 23, $"{Burmese1957Tika}/{Tik_Vin_Vajirabuddhi_1957}", new[] { 390, 506 });
		addSource("vin07t.nrf.xml", SourceType.Burmese1957, 9, $"{Burmese1957Tika}/{Tik_Vin_Vimativinodani1_1957}");
		addVolume("vin07t.nrf.xml", SourceType.Burmese1957, 2, 18, $"{Burmese1957Tika}/{Tik_Vin_Vimativinodani2_1957}", new[] { 66, 82, 270 }); // blank pages, not scanned
		addSource("vin08t.nrf.xml", SourceType.Burmese1957, 4, $"{Burmese1957Tika}/{Tik_Vin_Vinayalankara1_1957}"); // two pages per PDF page (#1167)
		addVolume("vin08t.nrf.xml", SourceType.Burmese1957, 2, 6, $"{Burmese1957Tika}/{Tik_Vin_Vinayalankara2_1957}"); // two pages per PDF page (#1167)
		addSource("vin09t.nrf.xml", SourceType.Burmese1957, 19, $"{Burmese1957Tika}/{Tik_Vin_KankhaPurana_1957}", new[] { 118, 416, 417, 450 });
		addSource("vin10t.nrf.xml", SourceType.Burmese1957, 15, $"{Burmese1957Tika}/{Tik_Vin_Vinayavinicchaya_1957}");
		addSource("vin11t.nrf.xml", SourceType.Burmese1957, 15, $"{Burmese1957Tika}/{Tik_Vin_VinayavinicchayaTika1_1957}");
		addVolume("vin11t.nrf.xml", SourceType.Burmese1957, 2, 9, $"{Burmese1957Tika}/{Tik_Vin_VinayavinicchayaTika2_1957}");
		addSource("vin12t.nrf.xml", SourceType.Burmese1957, 12, $"{Burmese1957Tika}/{Tik_Vin_Pacityadiyojana_1957}", new[] { 408, 546 }); // two pages per PDF page (#1167)
		addSource("vin13t.nrf.xml", SourceType.Burmese1957, 15, $"{Burmese1957Tika}/{Tik_Vin_Khuddasikkha_1957}", new[] { 46, 58, 236, 442 }, extraPagesAfter: new[] { 427, 427 },
			pageOverrides: new() { [47] = 61, [48] = 60 }); // scan binds print 48 before 47

		// =============================================
		// Anya (Other Texts) Mappings
		// =============================================

		// --- Visuddhimagga ---
		// e0101n and e0102n are Mula (root text), e0103n and e0104n are Mahatika (sub-commentary)
		// e0105n is the Nidanakatha (introduction/origin story)
		// Each scan is listed under the year it was printed, read from its printer's line or title page (#1279).
		addSource("e0101n.mul.xml", SourceType.Burmese1957, 7, $"{BurmeseAnyaVisuddhimagga}/{Anya_Visuddhimagga1}");
		addSource("e0102n.mul.xml", SourceType.Burmese1957, 6, $"{BurmeseAnyaVisuddhimagga}/{Anya_Visuddhimagga2}");
		addSource("e0103n.att.xml", SourceType.Burmese1960, 8, $"{BurmeseAnyaVisuddhimagga}/{Anya_VisuddhimaggaMahatika1}");
		addSource("e0104n.att.xml", SourceType.Burmese1960, 8, $"{BurmeseAnyaVisuddhimagga}/{Anya_VisuddhimaggaMahatika2}");
		addSource("e0105n.nrf.xml", SourceType.Burmese1960, 2, $"{BurmeseAnyaVisuddhimagga}/{Anya_VisuddhimaggaNidanakatha}");

		// --- Anya groups 2–9 (#418) ---
		// PATHS are mapped here. START PAGES come from inspecting each scan — a person opening the PDF and
		// reading where the text actually begins. There is nothing to derive them from. 18 are now real
		// (a reviewer's survey, #840); the 14 still reading 1 are the ones that survey has not reached, so
		// a 1 here means "not yet measured", NOT "starts on page 1".
		//
		// A wrong start page is silent — the PDF opens, at the wrong place, and looks like a mapping that
		// works. Each real number below was cross-checked against the mapped PDF's own filename first.
		// Books whose text has no source PDF in the Anya set are intentionally left unmapped (no button).

		// Saṅgāyana Pucchā-Vissajjanā. e0902-e0905 number each volume from 1, and each volume has its own PDF (#546).
		// e0907 has no PDF.
		addSource("e0901n.nrf.xml", SourceType.BurmeseAnya, 18, $"{BurmeseAnyaSangayana}/1. Dīghanikāya (Pu-Vi).pdf", new[] { 134, 230 });
		addSource("e0902n.nrf.xml", SourceType.BurmeseAnya, 12, $"{BurmeseAnyaSangayana}/2. Majjhimanikāya (Pu-Vi)_Vol 1.pdf");
		addVolume("e0902n.nrf.xml", SourceType.BurmeseAnya, 2, 13, $"{BurmeseAnyaSangayana}/2. Majjhimanikāya (Pu-Vi)_Vol 2.pdf", new[] { 144 }); // 144 probably blank
		addSource("e0903n.nrf.xml", SourceType.BurmeseAnya, 15, $"{BurmeseAnyaSangayana}/3. Saṃyuttanikāya (Pu-Vi)_Vol 1.pdf");
		addVolume("e0903n.nrf.xml", SourceType.BurmeseAnya, 2, 24, $"{BurmeseAnyaSangayana}/3. Saṃyuttanikāya (Pu-Vi)_Vol 2.pdf");
		addSource("e0904n.nrf.xml", SourceType.BurmeseAnya, 20, $"{BurmeseAnyaSangayana}/4. Aṅguttaranikāya (Pu-Vi)_Vol 1.pdf", new[] { 188 }); // the scan lacks the blank print 188
		addVolume("e0904n.nrf.xml", SourceType.BurmeseAnya, 2, 9, $"{BurmeseAnyaSangayana}/4. Aṅguttaranikāya (Pu-Vi)_Vol 2.pdf", new[] { 36, 37, 136, 137 }); // 37 and 137 carry text
		addSource("e0905n.nrf.xml", SourceType.BurmeseAnya, 15, $"{BurmeseAnyaSangayana}/5. Vinayapiṭaka (Pu-Vi)_Vol 1.pdf");
		addVolume("e0905n.nrf.xml", SourceType.BurmeseAnya, 2, 19, $"{BurmeseAnyaSangayana}/5. Vinayapiṭaka (Pu-Vi)_Vol 2.pdf");
		addSource("e0906n.nrf.xml", SourceType.BurmeseAnya, 8, $"{BurmeseAnyaSangayana}/6. Abhidhammapiṭaka (Pu-Vi).pdf", new[] { 26, 27 });

		// Leḍī Sayāḍo. e0301 (Paramatthadīpanī) has no PDF.
		addSource("e0201n.nrf.xml", SourceType.BurmeseAnya, 112, $"{BurmeseAnyaLedi}/1. Niruttidīpanī.pdf", extraPagesAfter: new[] { 109, 109 });
		addSource("e0401n.nrf.xml", SourceType.BurmeseAnya, 8, $"{BurmeseAnyaLedi}/3. Anudīpanīpāṭha.pdf", new[] { 114, 115 }, extraPagesAfter: new[] { 85, 85 });
		addSource("e0501n.nrf.xml", SourceType.BurmeseAnya, 176, $"{BurmeseAnyaLedi}/4. Paṭṭhānuddesa dīpanīpāṭha_printed.pdf");

		// Buddha-vandanā. e0603–e0608 have no PDF.
		addSource("e0601n.nrf.xml", SourceType.BurmeseAnya, 14, $"{BurmeseAnyaBuddhaVandana}/1. Namakkāraṭīkā.pdf");
		addSource("e0602n.nrf.xml", SourceType.BurmeseAnya, 4, $"{BurmeseAnyaBuddhaVandana}/2. Mahāpaṇāmapāṭha.pdf", new[] { 53, 115, 177 });

		// Vaṃsa. e0701 (Cūḷagandhavaṃsa) has no PDF. e0703 (Mahāvaṃsa) is multi-vol → Vol 1.
		addSource("e0702n.nrf.xml", SourceType.BurmeseAnya, 16, $"{BurmeseAnyaVamsa}/3. Sāsanavaṃsappadīpikā.pdf", new[] { 186, 187 }, extraPagesAfter: new[] { 161, 161 });
		addSource("e0703n.nrf.xml", SourceType.BurmeseAnya, 7, $"{BurmeseAnyaVamsa}/2. Mahāvaṃsa (Vol-1).pdf", new[] { 206, 207, 208, 209, 210, 211, 212, 213, 214, 215, 253 });
		// e0704n (Chakesadhātuvaṃsa) was transcribed from this print (tipitaka-xml#3420). Its text runs from print 9 to 27;
		// print 9 is PDF 10, checked on screen with the maintainer 2026-12-17.
		addSource("e0704n.nrf.xml", SourceType.BurmeseAnya, 2, $"{BurmeseAnyaVamsa}/4. Chakesadhātuvaṃsa.pdf");

		// Byākaraṇa (grammar). e0808/e0809/e0811 share one combined PDF (offsets to distinguish → deferred).
		// e0812 (Subodhālaṅkāraṭīkā) has no PDF.
		addSource("e0801n.nrf.xml", SourceType.BurmeseAnya, 17, $"{BurmeseAnyaByakarana}/2. Moggallānabyākaraṇaṃ.pdf");
		addSource("e0802n.nrf.xml", SourceType.BurmeseAnya, 17, $"{BurmeseAnyaByakarana}/1. Kaccāyanabyākaraṇaṃ_1990.pdf");
		addSource("e0803n.nrf.xml", SourceType.BurmeseAnya, 5, $"{BurmeseAnyaByakarana}/3. Saddanītippakaraṇaṃ (padamālā).pdf");
		addSource("e0804n.nrf.xml", SourceType.BurmeseAnya, 8, $"{BurmeseAnyaByakarana}/4. Saddanītippakaraṇaṃ (dhātumālā).pdf", new[] { 374 }, extraPagesAfter: new[] { 269, 269, 352 });
		// e0814n has no page markers yet, so View Source opens this PDF at its start page (#1179). Print page 1 is PDF
		// page 1: [fsnow, 2026-12-03] "it is page 1. There is no cover or front matter."
		addSource("e0814n.nrf.xml", SourceType.BurmeseAnya, 1, $"{BurmeseAnyaByakarana}/5. Saddanītippakaraṇaṃ (suttamālā).pdf");
		// e0815n (Mukhamattadīpanī, the Nyāsa): [fsnow, 2026-12-18] "PDF page 39 is print 1".
		addSource("e0815n.nrf.xml", SourceType.BurmeseAnya, 39, $"{BurmeseAnyaByakarana}/15. Mukhamattadīpanī (Nyāsa).pdf");
		addSource("e0805n.nrf.xml", SourceType.BurmeseAnya, 36, $"{BurmeseAnyaByakarana}/6. Padarūpasiddhi.pdf");
		addSource("e0806n.nrf.xml", SourceType.BurmeseAnya, 4, $"{BurmeseAnyaByakarana}/7. Moggallānapañcikā.pdf", extraPagesAfter: new[] { 211 });
		addSource("e0807n.nrf.xml", SourceType.BurmeseAnya, 17, $"{BurmeseAnyaByakarana}/8. Payogasiddhipāṭha.pdf");
		// e0808n and e0811n: the XML's page markers are 52 below this scan's print pages, at the same breaks (read by eye,
		// 2026-11-28: marker 192 is print 244 at PDF 250, 201 is 253 at PDF 259; e0811n 156 is 208 at PDF 214, 189 is 241 at
		// PDF 247). They are kept: [fsnow, 2026-11-28] "there may be an edition that was the actual source that matches the
		// <pb> numbers". So both start at 59, the scan's print start 7 plus 52, for this scan's hash; a scan of that
		// edition would get its own addVersion.
		addSource("e0808n.nrf.xml", SourceType.BurmeseAnya, 59, $"{BurmeseAnyaByakarana}/9. Vuttodaya 10. Abhidhānappadīpikāpātha 12. Subodhālaṅkāro.pdf");
		addSourceVersions("e0808n.nrf.xml", SourceType.BurmeseAnya, "k9xBQOYvUMDjuKy8egBBCIgF2Yc=");
		addSource("e0809n.nrf.xml", SourceType.BurmeseAnya, 9, $"{BurmeseAnyaByakarana}/9. Vuttodaya 10. Abhidhānappadīpikāpātha 12. Subodhālaṅkāro.pdf");
		addSource("e0810n.nrf.xml", SourceType.BurmeseAnya, 21, $"{BurmeseAnyaByakarana}/11. Abhidhānappadīpikāṭīkā.pdf");
		addSource("e0811n.nrf.xml", SourceType.BurmeseAnya, 59, $"{BurmeseAnyaByakarana}/9. Vuttodaya 10. Abhidhānappadīpikāpātha 12. Subodhālaṅkāro.pdf");
		addSourceVersions("e0811n.nrf.xml", SourceType.BurmeseAnya, "k9xBQOYvUMDjuKy8egBBCIgF2Yc=");
		// e0813n holds both volumes of the Bālāvatāra (VipassanaTech/tipitaka-xml#3413): [fsnow, 2026-12-15] "We decided to
		// merge the new vol 2 book into vol 1. So that will be another book with one XML to 2 PDFs." Volume 1's page markers
		// are 1.NNNN, volume 2's 2.NNNN. Volume 1's PDF was uploaded 2026-12-16, its duplicate scans already dropped: print 1
		// at PDF 160. Volume 2's PDF is the one unlinked from e0813n in #841 when the XML held volume 1 alone, renamed
		// 2026-12-16 from "14. Bālāvatāra gaṇṭhipadatthavinicchayasāra.pdf". Checked on screen 2026-12-16: volume 1 print
		// 1/128/254/256 at PDF 160/287/413/415; volume 2 print 1/200/395 at PDF 33/232/427.
		addSource("e0813n.nrf.xml", SourceType.BurmeseAnya, 160, $"{BurmeseAnyaByakarana}/14a. Bālāvatāra gaṇṭhipadatthavinicchayasāra (Vol-1).pdf");
		addVolume("e0813n.nrf.xml", SourceType.BurmeseAnya, 2, 33, $"{BurmeseAnyaByakarana}/14b. Bālāvatāra gaṇṭhipadatthavinicchayasāra (Vol-2).pdf", new[] { 69 }, extraPagesAfter: new[] { 116, 116 });

		// Nīti. e1002 (Nītimañjarī), e1005 (Lokanīti), e1006 (Suttantanīti) have no PDF.
		addSource("e1001n.nrf.xml", SourceType.BurmeseAnya, 31, $"{BurmeseAnyaNiti}/6. Kavidappaṇanīti.pdf");
		addSource("e1003n.nrf.xml", SourceType.BurmeseAnya, 3, $"{BurmeseAnyaNiti}/5. Dhammanīti.pdf", new[] { 134 });
		addSource("e1004n.nrf.xml", SourceType.BurmeseAnya, 7, $"{BurmeseAnyaNiti}/4. Mahārahanīti.pdf");
		addSource("e1007n.nrf.xml", SourceType.BurmeseAnya, 10, $"{BurmeseAnyaNiti}/3. Sūrassatinīti.pdf", new[] { 5, 20, 21, 25, 26 }, extraPagesAfter: new[] { 11, 11, 11, 103, 103 });
		// The PDF holds part 1 only; no scan of part 2 has been found (2026-12-13). In part 2 View Source opens a
		// placeholder page. [suggestion] That was an agent's choice, not a requirement; asked whether to grey the
		// button out instead: [fsnow, 2026-12-13] "Let's leave it. I don't have a strong feeling about it."
		addVolumeWithoutScan("e1007n.nrf.xml", SourceType.BurmeseAnya, 2);
		addSource("e1008n.nrf.xml", SourceType.BurmeseAnya, 5, $"{BurmeseAnyaNiti}/10. Cāṇakyanīti.pdf", extraPagesAfter: new[] { 19, 19, 25, 25, 29, 29, 43, 43, 47, 47 });
		addSource("e1009n.nrf.xml", SourceType.BurmeseAnya, 7, $"{BurmeseAnyaNiti}/8. Naradakkhadīpanī.pdf");
		addSource("e1010n.nrf.xml", SourceType.BurmeseAnya, 27, $"{BurmeseAnyaNiti}/9. Caturārakkhadīpanī and Kāyapaccavekkhana.pdf");

		// Pakiṇṇaka. e1102 (Sīmavisodhanī) has no PDF.
		addSource("e1101n.nrf.xml", SourceType.BurmeseAnya, 15, $"{BurmeseAnyaPakinnaka}/1. Rasavāhinī.pdf");
		addSource("e1103n.nrf.xml", SourceType.BurmeseAnya, 10, $"{BurmeseAnyaPakinnaka}/3. Vessantaragīti.pdf");

		// Sīhaḷa. e1203 (Dāṭhāvaṃsa) + e1205 (Dhātuvaṃsa) share one combined PDF. The other 11 texts have no PDF.
		// e1201 (the Moggallāna pañcikā) was transcribed from this print (tipitaka-xml#3583) and has its Myanmar pages, 33-416.
		addSource("e1201n.nrf.xml", SourceType.BurmeseAnya, 16, $"{BurmeseAnyaSihala}/1. Moggallāna vuttivivaraṇapañcikā (with Moggallānabyākaraṇaṃ).pdf");
		// The other three carry no Myanmar page markers, only ed="O", so they are mapped by their O pages. (#1100)
		// e1209's PDF is a Burmese edition with Burmese and English translations: it omits the XML's verse 1
		// (laṅkissaro jayatu…), so its verse N is the XML's N+1, and its pages run far longer than the O pages.
		addSource("e1203n.nrf.xml", SourceType.BurmeseAnya, 15, $"{BurmeseAnyaSihala}/3. and 5. Dāṭhāvaṃsa_Dhātuvaṃsa.pdf", pageEdition: PageEdition.Other);
		addSource("e1205n.nrf.xml", SourceType.BurmeseAnya, 145, $"{BurmeseAnyaSihala}/3. and 5. Dāṭhāvaṃsa_Dhātuvaṃsa.pdf", pageEdition: PageEdition.Other);
		addSource("e1209n.nrf.xml", SourceType.BurmeseAnya, 20, $"{BurmeseAnyaSihala}/9. Telakaṭāhagāthā Pali Burmese English.pdf", pageEdition: PageEdition.Other);

		// Repaired PDFs (#1136). Each repaired scan has a placeholder page for every print page the scan lacks,
		// in print order, and drops pages scanned twice. Its mapping goes under its own hash and is the latest;
		// addSourceVersions lists the original and every earlier SharePoint version with the same pages, which
		// keep the addSource mapping above. Books on a repaired PDF whose mapping is unchanged have no entries.
		// The truncated SharePoint uploads (1957 Jātaka-aṭṭhakathā-6 v1-v2, 2010 Khuddaka v1-v2) are listed with
		// the originals: offline, the app still serves a cached copy that is not intact. (#1136 review)
		// 1957 edition/1 - Mula - Vinaya/Cūḷavaggapāḷi.pdf
		addSourceVersions("vin02m3.mul.xml", SourceType.Burmese1957, "Wsa4s3SaRHbMo8LdD1OqQO3trbw=");
		addVersion("vin02m3.mul.xml", SourceType.Burmese1957, new[] { "T0oYCRsot789+NYr+2B6nTmBqz8=" }, 11, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/2 - Mula - Sutta, the three Aṅguttara volumes: a placeholder for the blank print page between two
		// nipātas that the scan lacks (306, 394 and 514), so the last book in each starts with the others (#1136).
		addSourceVersions("s0402m3.mul.xml", SourceType.Burmese1957, "h3ZQuxzPBYRwzaLNSIcZew5WTQI=");
		addVersion("s0402m3.mul.xml", SourceType.Burmese1957, new[] { "89ht+s5bhqNQL9nuQrayTdVH9EI=" }, 32, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		addSourceVersions("s0403m3.mul.xml", SourceType.Burmese1957, "CLhJkonFWwsceS0NaBbF8X8DKGw=");
		addVersion("s0403m3.mul.xml", SourceType.Burmese1957, new[] { "V/zOuyOAblaDNg/C2DsSXFNxrEM=" }, 19, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		addSourceVersions("s0404m4.mul.xml", SourceType.Burmese1957, "qwGRr7ltgTAB/qvW0KARBRpZFcE=");
		addVersion("s0404m4.mul.xml", SourceType.Burmese1957, new[] { "UsZ8sAMr0o3Fz6sl7Rucrsql/jk=" }, 23, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/2 - Mula - Sutta/Vimānavatthu-Petavatthu-Theragāthā-Therīgāthāpāḷi.pdf: placeholders for the blank
		// print 126 (before the Petavatthu) and 376 (before the Therīgāthā), which the scan lacks, so all four books start at 17.
		addSourceVersions("s0507m.mul.xml", SourceType.Burmese1957, "GIjes6yYhsptelyPZNvyE1mnSYI=");
		addVersion("s0507m.mul.xml", SourceType.Burmese1957, new[] { "Y+bulCxKqCEAnwTX5NykEgmTqjE=" }, 17, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		addSourceVersions("s0508m.mul.xml", SourceType.Burmese1957, "GIjes6yYhsptelyPZNvyE1mnSYI=");
		addVersion("s0508m.mul.xml", SourceType.Burmese1957, new[] { "Y+bulCxKqCEAnwTX5NykEgmTqjE=" }, 17, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		addSourceVersions("s0509m.mul.xml", SourceType.Burmese1957, "GIjes6yYhsptelyPZNvyE1mnSYI=");
		addVersion("s0509m.mul.xml", SourceType.Burmese1957, new[] { "Y+bulCxKqCEAnwTX5NykEgmTqjE=" }, 17, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/2 - Mula - Sutta/Apadānapāḷi–2- Buddhavaṃsa- Cariyāpiṭakapāḷi.pdf
		addSourceVersions("s0510m2.mul.xml", SourceType.Burmese1957, "E8/CNp8yd4luMMTq+HgV7G2x7zc=");
		addVersion("s0510m2.mul.xml", SourceType.Burmese1957, new[] { "38dsMrQYiSp9vxAU8/Zu+fPvv7M=" }, 16, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/2 - Mula - Sutta/Apadānapāḷi–2- Buddhavaṃsa- Cariyāpiṭakapāḷi.pdf
		addSourceVersions("s0511m.mul.xml", SourceType.Burmese1957, "E8/CNp8yd4luMMTq+HgV7G2x7zc=");
		addVersion("s0511m.mul.xml", SourceType.Burmese1957, new[] { "38dsMrQYiSp9vxAU8/Zu+fPvv7M=" }, 16, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/2 - Mula - Sutta/Apadānapāḷi–2- Buddhavaṃsa- Cariyāpiṭakapāḷi.pdf
		addSourceVersions("s0512m.mul.xml", SourceType.Burmese1957, "E8/CNp8yd4luMMTq+HgV7G2x7zc=");
		addVersion("s0512m.mul.xml", SourceType.Burmese1957, new[] { "38dsMrQYiSp9vxAU8/Zu+fPvv7M=" }, 16, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/2 - Mula - Sutta/Jātakapāḷi-1.pdf
		addSourceVersions("s0513m.mul.xml", SourceType.Burmese1957, "JHu2HztSutryWinBV/EVq75OmAo=");
		addVersion("s0513m.mul.xml", SourceType.Burmese1957, new[] { "j3fyX2ya3OYAauGwibJ5eXHbhII=" }, 27, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/2 - Mula - Sutta/Khuddakapāṭha-Dhammapada-Udāna-Itivuttaka-Suttanipātapāḷi.pdf: placeholders for
		// the blank print 12 and 194 (between texts) and 276-278 make one page run, so all five books start at 25.
		addSourceVersions("s0502m.mul.xml", SourceType.Burmese1957, "I8IsbBn+WIN6z+wMaSDL1q1wUTw=", "+a/0OYN6wnSnRFDAQuOQcAB56cE=");
		addVersion("s0502m.mul.xml", SourceType.Burmese1957, new[] { "Dlm9hZQ61Yc56xLsWtGTx2uFZbo=" }, 25, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		addSourceVersions("s0503m.mul.xml", SourceType.Burmese1957, "I8IsbBn+WIN6z+wMaSDL1q1wUTw=", "+a/0OYN6wnSnRFDAQuOQcAB56cE=");
		addVersion("s0503m.mul.xml", SourceType.Burmese1957, new[] { "Dlm9hZQ61Yc56xLsWtGTx2uFZbo=" }, 25, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		addSourceVersions("s0504m.mul.xml", SourceType.Burmese1957, "I8IsbBn+WIN6z+wMaSDL1q1wUTw=", "+a/0OYN6wnSnRFDAQuOQcAB56cE=");
		addVersion("s0504m.mul.xml", SourceType.Burmese1957, new[] { "Dlm9hZQ61Yc56xLsWtGTx2uFZbo=" }, 25, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		addSourceVersions("s0505m.mul.xml", SourceType.Burmese1957, "I8IsbBn+WIN6z+wMaSDL1q1wUTw=", "+a/0OYN6wnSnRFDAQuOQcAB56cE=");
		addVersion("s0505m.mul.xml", SourceType.Burmese1957, new[] { "Dlm9hZQ61Yc56xLsWtGTx2uFZbo=" }, 25, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/2 - Mula - Sutta/Mahāniddesapāḷi.pdf
		addSourceVersions("s0515m.mul.xml", SourceType.Burmese1957, "4pD0FRbn9EA1vSVlqjBx9PchV7o=");
		addVersion("s0515m.mul.xml", SourceType.Burmese1957, new[] { "Hb3n6EXa8p04JCwpShEnPeCcyIY=" }, 5, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/2 - Mula - Sutta/Netti-Peṭakopadesapāḷi.pdf
		addSourceVersions("s0519m.mul.xml", SourceType.Burmese1957, "KDPvQcdMDOfQIYUTt1icAwdNXlY=");
		addVersion("s0519m.mul.xml", SourceType.Burmese1957, new[] { "VCV4d/o6SeKVc2sGfL85OddUWcY=" }, 7, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/2 - Mula - Sutta/Netti-Peṭakopadesapāḷi.pdf
		addSourceVersions("s0520m.nrf.xml", SourceType.Burmese1957, "KDPvQcdMDOfQIYUTt1icAwdNXlY=");
		addVersion("s0520m.nrf.xml", SourceType.Burmese1957, new[] { "VCV4d/o6SeKVc2sGfL85OddUWcY=" }, 7, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/2 - Mula - Sutta/Paṭisambhidāmaggapāḷi.pdf: placeholders for 214-215 and 374-375, two leaves the scan lacks.
		addSourceVersions("s0517m.mul.xml", SourceType.Burmese1957, "8WX+EoGnli4XMxdGe2lk1H4URd8=");
		addVersion("s0517m.mul.xml", SourceType.Burmese1957, new[] { "NAr8S74yMYa2syJ43Hs5h0f/YDw=" }, 10, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/2 - Mula - Sutta/Sagāthāvagga-Nidānavaggasaṃyuttapāḷi.pdf
		addSourceVersions("s0301m.mul.xml", SourceType.Burmese1957, "eG7qLjxIdO+MgT7alwe1QfSovek=");
		addVersion("s0301m.mul.xml", SourceType.Burmese1957, new[] { "cDTg3BkOMaoVSusWg+pcIYaGjKk=" }, 38, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/2 - Mula - Sutta/Sagāthāvagga-Nidānavaggasaṃyuttapāḷi.pdf
		addSourceVersions("s0302m.mul.xml", SourceType.Burmese1957, "eG7qLjxIdO+MgT7alwe1QfSovek=");
		addVersion("s0302m.mul.xml", SourceType.Burmese1957, new[] { "cDTg3BkOMaoVSusWg+pcIYaGjKk=" }, 38, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/3 - Mula - Abhidhamma/Paṭṭhānapāḷi-2.pdf: the second copy of print 94-95 (PDF 123-124) is dropped.
		addSourceVersions("abh03m8.mul.xml", SourceType.Burmese1957, "yyftrOWbRHlZzLZ9a3LL1mtgdfQ=");
		addVersion("abh03m8.mul.xml", SourceType.Burmese1957, new[] { "/ATfTR4MHai+XQjaGAcNztQz+Ik=" }, 28, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/3 - Mula - Abhidhamma/Paṭṭhānapāḷi-3.pdf
		addSourceVersions("abh03m9.mul.xml", SourceType.Burmese1957, "utVPF2dh9ZFxOYrJM8AyS3Vi9UU=");
		addVersion("abh03m9.mul.xml", SourceType.Burmese1957, new[] { "MwXHO98dzkk+Aw/KiODIpGJ6fbg=" }, 7, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/3 - Mula - Abhidhamma/Paṭṭhānapāḷi-4.pdf
		addSourceVersions("abh03m10.mul.xml", SourceType.Burmese1957, "kJ8ZWZngW+g+jP8gjRs5S7HPCLM=");
		addVersion("abh03m10.mul.xml", SourceType.Burmese1957, new[] { "k0iZ5/EFRCCJ9M/HeC/LPS1gbiQ=" }, 10, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/3 - Mula - Abhidhamma/Paṭṭhānapāḷi-5.pdf
		addSourceVersions("abh03m11.mul.xml", SourceType.Burmese1957, "rqSNenXbNbqz1zlXD10lA4rNFDk=");
		addVersion("abh03m11.mul.xml", SourceType.Burmese1957, new[] { "qBwk3Z4/Cpfc+mEXzCxd+cvEiRc=" }, 6, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/3 - Mula - Abhidhamma/Yamakapāḷi-1.pdf
		addSourceVersions("abh03m4.mul.xml", SourceType.Burmese1957, "x6uxixkVBew2hmCZNBvt8ol9tx4=");
		addVersion("abh03m4.mul.xml", SourceType.Burmese1957, new[] { "afRwzTxdz0yz3xH2oqSnHLJSr7c=" }, 10, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/4 - Atthakatha/Apadāna-aṭṭhakathā-1.pdf
		addSourceVersions("s0510a.att.xml", SourceType.Burmese1957, "PAuljelsXWxA/z1+R96JraAakts=");
		addVersion("s0510a.att.xml", SourceType.Burmese1957, new[] { "ZZx53zzIkplk/GxjNqZeMn6nQjw=" }, 4, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/4 - Atthakatha/Cariyāpiṭaka-aṭṭhakathā.pdf
		addSourceVersions("s0512a.att.xml", SourceType.Burmese1957, "TaADCf3Axspv5J+kRghFVUxd+UM=");
		addVersion("s0512a.att.xml", SourceType.Burmese1957, new[] { "QanA4ssdOqr3HMP+sEsvuTB+nu8=" }, 5, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/4 - Atthakatha/Cūḷaniddesa-aṭṭhakathā Netti-aṭṭhakathā.pdf
		addSourceVersions("s0519a.att.xml", SourceType.Burmese1957, "QfXediggzuU3ELD4Ais0obmKuI4=", "lrK5egfzxACLCKL02nYs15Yuhjo=", "73CSUoFa5/v7KiRjPpk6f/JP3sw=", "jZe9JGGg9pknNWmw5dFRIFU+oOk=");
		addVersion("s0519a.att.xml", SourceType.Burmese1957, new[] { "dmzsUciIETb1wQzzaTXnUBuj2A0=" }, 181, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/4 - Atthakatha/Duka-tika-catukkanipāta-aṭṭhakathā.pdf
		addSourceVersions("s0402a.att.xml", SourceType.Burmese1957, "vRnMOu5vP+98BTZ+y+SBf87JLZo=");
		addVersion("s0402a.att.xml", SourceType.Burmese1957, new[] { "xMMwUf3W9JrnuGjw+RCzRKS78I4=" }, 19, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/4 - Atthakatha/Jātaka-aṭṭhakathā-3.pdf: PDF 417-418 are a second photograph of print 406-407; the
		// repaired copy drops them.
		addSourceVersions("s0513a3.att.xml", SourceType.Burmese1957, "xHn//SNhCcD1yIYTOACdz2SS4QY=");
		addVersion("s0513a3.att.xml", SourceType.Burmese1957, new[] { "URN2KvB8wideZazNPDLC/DBNa5c=" }, 10, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/4 - Atthakatha/Jātaka-aṭṭhakathā-4.pdf
		addSourceVersions("s0513a4.att.xml", SourceType.Burmese1957, "iyC2HM/MBWsn0+jiLNbYJfuhIb8=");
		addVersion("s0513a4.att.xml", SourceType.Burmese1957, new[] { "jyTk3xWgD+FKqIYp5qX9HdbQp3w=" }, 7, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/4 - Atthakatha/Jātaka-aṭṭhakathā-6.pdf
		addSourceVersions("s0514a2.att.xml", SourceType.Burmese1957, "SbkkegXimNanqOJeMQjmihMhRFU=", "xNS9kNzYH9UfrNd2wgqBQxHWuYY=", "LhLr8yyBr7umdTED2rbiH/Ra4l0=");
		addVersion("s0514a2.att.xml", SourceType.Burmese1957, new[] { "PqM1eF24EmPY8cUqKr/5w4NRVQI=" }, 4, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/4 - Atthakatha/Jātaka-aṭṭhakathā-7.pdf
		addSourceVersions("s0514a3.att.xml", SourceType.Burmese1957, "Dzl5/VjvCZffTZUVZJ9+UsabHPw=");
		addVersion("s0514a3.att.xml", SourceType.Burmese1957, new[] { "LlFJbfvG1c/5YybLPzi2bIgAx0A=" }, 4, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/4 - Atthakatha/Mahāniddesa-aṭṭhakathā.pdf
		addSourceVersions("s0515a.att.xml", SourceType.Burmese1957, "gmWho2grRCE10FLiyfn7GXgIXSA=");
		addVersion("s0515a.att.xml", SourceType.Burmese1957, new[] { "lZpE0kuyG/u4p7dW23S4Peq/qVM=" }, 4, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/4 - Atthakatha/Pañcakanipātādi-aṭṭhakathā.pdf
		addSourceVersions("s0403a.att.xml", SourceType.Burmese1957, "cw4yQ1bzr3gNUtFhjcmmSPvzzdU=");
		addVersion("s0403a.att.xml", SourceType.Burmese1957, new[] { "PwL+ktJWWBmYJ8Jwtz82dzrQLL4=" }, 27, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/4 - Atthakatha/Pañcakanipātādi-aṭṭhakathā.pdf
		addSourceVersions("s0404a.att.xml", SourceType.Burmese1957, "cw4yQ1bzr3gNUtFhjcmmSPvzzdU=");
		addVersion("s0404a.att.xml", SourceType.Burmese1957, new[] { "PwL+ktJWWBmYJ8Jwtz82dzrQLL4=" }, 27, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/4 - Atthakatha/Pañcappakaraṇa-aṭṭhakathā.pdf
		addSourceVersions("abh03a.att.xml", SourceType.Burmese1957, "Q/mAX1/7SgrR5lNswrbGIRWkqRo=");
		addVersion("abh03a.att.xml", SourceType.Burmese1957, new[] { "ybj/ERY5/XsosWBIxPnUsQUZWrY=" }, 13, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/4 - Atthakatha/Petavatthu-aṭṭhakathā.pdf
		addSourceVersions("s0507a.att.xml", SourceType.Burmese1957, "6HkMg+k5Xe55tC8zVI6Z/27igXA=");
		addVersion("s0507a.att.xml", SourceType.Burmese1957, new[] { "Cx2+QUVZ+cRmp9/9jY519t6it6Y=" }, 6, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/4 - Atthakatha/Pācityādi-aṭṭhakathā.pdf: a placeholder for the blank print 232 between vin02a1 and
		// vin02a2, which the scan lacks, so vin02a2 starts with vin02a1.
		addSourceVersions("vin02a2.att.xml", SourceType.Burmese1957, "SQRURAhSoUKeAXhFgGTpmyPEKEI=");
		addVersion("vin02a2.att.xml", SourceType.Burmese1957, new[] { "Qd7Psubkily0HMJXXcruAEcOotE=" }, 11, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/4 - Atthakatha/Nidānavagga-Khandhavagga-aṭṭhakathā.pdf: a placeholder for the blank print 228
		// between s0302a and s0303a, which the scan lacks, so s0303a starts with s0302a.
		addSourceVersions("s0303a.att.xml", SourceType.Burmese1957, "WAITxVq9e9dcJiFuxNq/YQ/PZIs=");
		addVersion("s0303a.att.xml", SourceType.Burmese1957, new[] { "eIPdFRNsbtCUaMD62FwZiSJcoKE=" }, 18, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/4 - Atthakatha/Pārājikakaṇḍa-aṭṭhakathā-1.pdf
		addSourceVersions("vin01a.att.xml", SourceType.Burmese1957, "VC5tqb7PX+RW+T2gNKQQ70TZ2UQ=");
		// The scan also lacks print 258-259 (text). The first repaired copy (2026-11-27) missed that; the rebuild
		// (2026-12-05) has placeholders for them.
		addVersion("vin01a.att.xml", SourceType.Burmese1957, new[] { "5JtoIlHghSt/L1OdbP6fqYrADWs=" }, 15, missingPages: new[] { 258, 259 }, extraPagesAfter: null, pageOverrides: null);
		addVersion("vin01a.att.xml", SourceType.Burmese1957, new[] { "FInPDPrpxoRQzoKDTHqWeG/uL2Q=" }, 15, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/4 - Atthakatha/Suttanipāta-aṭṭhakathā - 1.pdf
		addSourceVersions("s0505a.att.xml", SourceType.Burmese1957, "W8sDu1I3p3VO1RMC1dXJKTcAMvk=");
		addVersion("s0505a.att.xml", SourceType.Burmese1957, new[] { "4WgK6uJ2SQgTAdCetI24S1x32yo=" }, 4, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/4 - Atthakatha/Uparipaṇṇāsa-aṭṭhakathā.pdf
		addSourceVersions("s0203a.att.xml", SourceType.Burmese1957, "NjuFiKaBGD7GPOA4O+DCv4UoWhg=");
		addVersion("s0203a.att.xml", SourceType.Burmese1957, new[] { "XQGXlyc1u3SNkeqto2QKSk2atZA=" }, 6, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/5 - Tika_/Saṃyuttaṭīkā -2.pdf: placeholders for the blank print 280 (between s0303t and s0304t)
		// and 392 (between s0304t and s0305t), which the scan lacks, so all four books start at 36.
		addSourceVersions("s0304t.tik.xml", SourceType.Burmese1957, "gmwr9eugHnpE8ogT3yjJJXQUKJw=");
		addVersion("s0304t.tik.xml", SourceType.Burmese1957, new[] { "k8iR2//07AjkO/lbQNFIdYyFl/A=" }, 36, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		addSourceVersions("s0305t.tik.xml", SourceType.Burmese1957, "gmwr9eugHnpE8ogT3yjJJXQUKJw=");
		addVersion("s0305t.tik.xml", SourceType.Burmese1957, new[] { "k8iR2//07AjkO/lbQNFIdYyFl/A=" }, 36, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/5 - Tika_/Majjhimapaṇṇāsa-Uparipaṇṇāsa-ṭīkā.pdf: a placeholder for the blank print 210 between
		// s0202t and s0203t, which the scan lacks, so s0203t starts with s0202t.
		addSourceVersions("s0203t.tik.xml", SourceType.Burmese1957, "WIinMGkWPY4pnmpAgZrlcfQg8iA=");
		addVersion("s0203t.tik.xml", SourceType.Burmese1957, new[] { "WSNfelAXTCR9mftQvXeBhxE/5Vg=" }, 9, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/5 - Tika_/Kaṅkhāvitaraṇī-aṭṭhakathā.pdf: a placeholder for the blank print 82 between the
		// pātimokkha texts and the Kaṅkhāvitaraṇī.
		addSourceVersions("vin04t.nrf.xml", SourceType.Burmese1957, "685TfCy+wz3XGxoc5TAtxEo1R/o=");
		addVersion("vin04t.nrf.xml", SourceType.Burmese1957, new[] { "KbkSaQmpaALSRmLRma1sqhS7JjU=" }, 19, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/5 - Tika_/Khuddasikkhā-mūlasikkhā.pdf
		addSourceVersions("vin13t.nrf.xml", SourceType.Burmese1957, "Y/967oP2IctGHKHw51LVUEn8sfk=", "RwBmROq0lVfqIvdRIB8d2RPgdTg=");
		addVersion("vin13t.nrf.xml", SourceType.Burmese1957, new[] { "8dpTHx/4GZ/UuovEyXg7OWOvrvk=" }, 15, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/5 - Tika_/Mohavicchedanī (abhidhammamātikā).pdf
		addSourceVersions("abh09t.nrf.xml", SourceType.Burmese1957, "NPsw+bjgFLxruwofd+WZrBaDV5Y=");
		addVersion("abh09t.nrf.xml", SourceType.Burmese1957, new[] { "hBTMAUlTe7yejYTfZjx38itNhS0=" }, 16, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/5 - Tika_/Pañcakanipātādi-ṭīkā.pdf
		addSourceVersions("s0403t.tik.xml", SourceType.Burmese1957, "nC2l7DW7xRnzEDsmzHIML5w1aQk=");
		addVersion("s0403t.tik.xml", SourceType.Burmese1957, new[] { "4r/swzBJkrdwepc+g6FGaDZ6Fsc=" }, 19, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/5 - Tika_/Pañcakanipātādi-ṭīkā.pdf
		addSourceVersions("s0404t.tik.xml", SourceType.Burmese1957, "nC2l7DW7xRnzEDsmzHIML5w1aQk=");
		addVersion("s0404t.tik.xml", SourceType.Burmese1957, new[] { "4r/swzBJkrdwepc+g6FGaDZ6Fsc=" }, 19, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/5 - Tika_/Pañcappakaraṇa-mūlaṭīkā-anuṭīkā.pdf
		addSourceVersions("abh03t.tik.xml", SourceType.Burmese1957, "Z7V7Qap5xZ9lF7DsIPf+3vs3UPE=");
		addVersion("abh03t.tik.xml", SourceType.Burmese1957, new[] { "xfiHVxwn5aWXd/pHxIkivff14uk=" }, 20, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/5 - Tika_/Pañcappakaraṇa-mūlaṭīkā-anuṭīkā.pdf
		addSourceVersions("abh05t.nrf.xml", SourceType.Burmese1957, "Z7V7Qap5xZ9lF7DsIPf+3vs3UPE=");
		addVersion("abh05t.nrf.xml", SourceType.Burmese1957, new[] { "xfiHVxwn5aWXd/pHxIkivff14uk=" }, 288, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/5 - Tika_/Sāratthadīpanī-ṭīkā-3.pdf
		addSourceVersions("vin02t.tik.xml", SourceType.Burmese1957, "XoIiKjAqkZuEvpWl2q24op2bYgQ=");
		addVersion("vin02t.tik.xml", SourceType.Burmese1957, new[] { "zBDUuJJsGMZKZTRgqKrwjeMW9DM=" }, 21, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/5 - Tika_/Vajirabuddhi-ṭīkā.pdf
		addSourceVersions("vin06t.nrf.xml", SourceType.Burmese1957, "jHzsEm2gqtxQGGLOYdmYufKqJcw=");
		addVersion("vin06t.nrf.xml", SourceType.Burmese1957, new[] { "NxB4zq+Bem/5jHiy+r+wzpvBc7I=" }, 23, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/5 - Tika_/Vinayasaṅgahaṭṭhakathā.pdf
		addSourceVersions("vin05t.nrf.xml", SourceType.Burmese1957, "Sr8VouZuPBV0MTqzkNMuduM3iQk=");
		addVersion("vin05t.nrf.xml", SourceType.Burmese1957, new[] { "neVqfeCsNbVEZ74xyRS+iaeyQB0=" }, 6, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 1957 edition/5 - Tika_/Kaṅkhāvitaraṇī purāṇa-abhinava-ṭīkā.pdf
		addSourceVersions("vin09t.nrf.xml", SourceType.Burmese1957, "Vc6wpHw0qBAwVDGvqsQB+U7dy4E=");
		addVersion("vin09t.nrf.xml", SourceType.Burmese1957, new[] { "bw5rmQnByMUxjO8bO+lz2LGYckM=" }, 19, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 2010 edition/Mula/011-Uparipaṇṇāsapāḷi.pdf
		addSourceVersions("s0203m.mul.xml", SourceType.Burmese2010, "vyARXtNNTaOQ1IuU10tho7UxsTU=");
		addVersion("s0203m.mul.xml", SourceType.Burmese2010, new[] { "TXEHVD81puhAyecc5ncb56EH19c=" }, 11, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 2010 edition/Mula/019-Khuddakapāṭha-Dhammapada-Udāna-Itivuttaka-Suttanipātapāḷi.pdf
		addSourceVersions("s0504m.mul.xml", SourceType.Burmese2010, "Tmvo85sbxXFyx58jEDFs37LIQOA=", "eQdF45DdbCF9pGZg3BW8lieHErE=", "n2SGHHE7VRYVs3h2sL+9uq5stbA=", "Nvtz/p0dz8g07VXosjAFml3OlrM=", "PgibTf5ftbHjtC0o3RC3tB3r75I=");
		addVersion("s0504m.mul.xml", SourceType.Burmese2010, new[] { "MKbkJRWUv/3aXrbjxbMebGWlBME=" }, 29, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 2010 edition/Mula/019-Khuddakapāṭha-Dhammapada-Udāna-Itivuttaka-Suttanipātapāḷi.pdf
		addSourceVersions("s0505m.mul.xml", SourceType.Burmese2010, "Tmvo85sbxXFyx58jEDFs37LIQOA=", "eQdF45DdbCF9pGZg3BW8lieHErE=", "n2SGHHE7VRYVs3h2sL+9uq5stbA=", "Nvtz/p0dz8g07VXosjAFml3OlrM=", "PgibTf5ftbHjtC0o3RC3tB3r75I=");
		addVersion("s0505m.mul.xml", SourceType.Burmese2010, new[] { "MKbkJRWUv/3aXrbjxbMebGWlBME=" }, 29, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 2010 edition/Mula/020-Vimānavatthu-PetavatthuTheragāthā-Therīgāthāpāḷi.pdf
		addSourceVersions("s0506m.mul.xml", SourceType.Burmese2010, "sRg7hQPopGDGTWUoJbtFte/8w1Q=", "V4T4V+I9Z9pMLbi5ZquS8cGcLYk=", "Ty8y64L5jpjZ3HCiMeXAiW/0J5A=", "56bDM0uInAlmOKNQWQLEKu1KFv8=", "0QWooHkZoT5KTJsjCLSnCo7FYLw=");
		addVersion("s0506m.mul.xml", SourceType.Burmese2010, new[] { "lDVq1QDHmETt0Rw+B7M6NVo03fw=" }, 21, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 2010 edition/Mula/020-Vimānavatthu-PetavatthuTheragāthā-Therīgāthāpāḷi.pdf
		addSourceVersions("s0507m.mul.xml", SourceType.Burmese2010, "sRg7hQPopGDGTWUoJbtFte/8w1Q=", "V4T4V+I9Z9pMLbi5ZquS8cGcLYk=", "Ty8y64L5jpjZ3HCiMeXAiW/0J5A=", "56bDM0uInAlmOKNQWQLEKu1KFv8=", "0QWooHkZoT5KTJsjCLSnCo7FYLw=");
		addVersion("s0507m.mul.xml", SourceType.Burmese2010, new[] { "lDVq1QDHmETt0Rw+B7M6NVo03fw=" }, 21, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 2010 edition/Mula/020-Vimānavatthu-PetavatthuTheragāthā-Therīgāthāpāḷi.pdf
		addSourceVersions("s0508m.mul.xml", SourceType.Burmese2010, "sRg7hQPopGDGTWUoJbtFte/8w1Q=", "V4T4V+I9Z9pMLbi5ZquS8cGcLYk=", "Ty8y64L5jpjZ3HCiMeXAiW/0J5A=", "56bDM0uInAlmOKNQWQLEKu1KFv8=", "0QWooHkZoT5KTJsjCLSnCo7FYLw=");
		addVersion("s0508m.mul.xml", SourceType.Burmese2010, new[] { "lDVq1QDHmETt0Rw+B7M6NVo03fw=" }, 21, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 2010 edition/Mula/020-Vimānavatthu-PetavatthuTheragāthā-Therīgāthāpāḷi.pdf
		addSourceVersions("s0509m.mul.xml", SourceType.Burmese2010, "sRg7hQPopGDGTWUoJbtFte/8w1Q=", "V4T4V+I9Z9pMLbi5ZquS8cGcLYk=", "Ty8y64L5jpjZ3HCiMeXAiW/0J5A=", "56bDM0uInAlmOKNQWQLEKu1KFv8=", "0QWooHkZoT5KTJsjCLSnCo7FYLw=");
		addVersion("s0509m.mul.xml", SourceType.Burmese2010, new[] { "lDVq1QDHmETt0Rw+B7M6NVo03fw=" }, 21, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 2010 edition/Mula/029-Dhammasaṅgaṇīpāḷi.pdf
		addSourceVersions("abh01m.mul.xml", SourceType.Burmese2010, "HR5T56+grlF+TULiozPOO+VBsEM=");
		addVersion("abh01m.mul.xml", SourceType.Burmese2010, new[] { "vTzMFbxHvMtnL8VheNhimfohLT4=" }, 23, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 2010 edition/Mula/036-Paṭṭhānapāḷi-1.pdf
		addSourceVersions("abh03m7.mul.xml", SourceType.Burmese2010, "PTSvuIPZ/q/Rk4DPw0xSFQrYT2s=");
		addVersion("abh03m7.mul.xml", SourceType.Burmese2010, new[] { "WU1qyNKQdpxeZPyQSLH7BqvXZXM=" }, 35, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 2010 edition/Mula/037-Paṭṭhānapāḷi-2.pdf
		addSourceVersions("abh03m8.mul.xml", SourceType.Burmese2010, "3Vq++SgDO6wh73dfqs/P+/bDjdk=");
		addVersion("abh03m8.mul.xml", SourceType.Burmese2010, new[] { "hTI/J32QB2fIMv+QAdjB652+sOI=" }, 31, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// 2010 edition/Mula/040-Paṭṭhānapāḷi-5.pdf
		addSourceVersions("abh03m11.mul.xml", SourceType.Burmese2010, "RQ3gNXYmLJQmVPd5o383+L23qII=");
		addVersion("abh03m11.mul.xml", SourceType.Burmese2010, new[] { "XtDswq3YrGaghc9RlIb+m3w7b/g=" }, 11, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// Anya/2. Saṅgāyana-puccha vissajjanā/1. Dīghanikāya (Pu-Vi).pdf
		addSourceVersions("e0901n.nrf.xml", SourceType.BurmeseAnya, "wi9p98or4JYf47zyrrK+Awm/jx4=");
		addVersion("e0901n.nrf.xml", SourceType.BurmeseAnya, new[] { "vQaiiHQNtglL2fUBMztrfScc2Y8=" }, 18, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// Anya/2. Saṅgāyana-puccha vissajjanā/4. Aṅguttaranikāya (Pu-Vi)_Vol 1.pdf: a placeholder for the blank print 188
		addSourceVersions("e0904n.nrf.xml", SourceType.BurmeseAnya, "tMHPdaPxosZuTrd+pt8Ve/q/r6E=");
		addVersion("e0904n.nrf.xml", SourceType.BurmeseAnya, new[] { "yIk+AqcUKXRHXvRYHmC02UkojKk=" }, 20, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// Anya/2. Saṅgāyana-puccha vissajjanā/6. Abhidhammapiṭaka (Pu-Vi).pdf
		addSourceVersions("e0906n.nrf.xml", SourceType.BurmeseAnya, "rNJLm3V771H28FutWP/RPT5DG+k=");
		addVersion("e0906n.nrf.xml", SourceType.BurmeseAnya, new[] { "EiQgmqyNruX07deNYJFaNP119GY=" }, 8, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// Anya/3. Leḍī sayāḍo gantha-saṅgaho/1. Niruttidīpanī.pdf
		addSourceVersions("e0201n.nrf.xml", SourceType.BurmeseAnya, "0C9xqa9G8qKkIXOUnRTEMGGR+K4=", "iOrxgHX/kcGPf/fmSVxETowmbB4=");
		addVersion("e0201n.nrf.xml", SourceType.BurmeseAnya, new[] { "p6/u4+7eChnup1mC91gGjmKCzwI=" }, 112, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// Anya/3. Leḍī sayāḍo gantha-saṅgaho/3. Anudīpanīpāṭha.pdf
		addSourceVersions("e0401n.nrf.xml", SourceType.BurmeseAnya, "Hry8vsD4gboGIVKllmSqRgJ11RY=");
		addVersion("e0401n.nrf.xml", SourceType.BurmeseAnya, new[] { "2xYNGLOjue5Lm6/mbym0Jm1oYyk=" }, 8, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// Anya/4. Buddha-vandanā gantha-saṅgaho/2. Mahāpaṇāmapāṭha.pdf
		addSourceVersions("e0602n.nrf.xml", SourceType.BurmeseAnya, "znxWIk825IzVvP9XXXp9mfPmbjs=");
		addVersion("e0602n.nrf.xml", SourceType.BurmeseAnya, new[] { "APfsKdS3hOvm3XqrcFmdoiq66n4=" }, 4, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// Anya/5. Vaṃsa-gantha-saṅgaho/2. Mahāvaṃsa (Vol-1).pdf
		addSourceVersions("e0703n.nrf.xml", SourceType.BurmeseAnya, "OB2u2HVIFLEvYPr3bJ/eZSjFZqU=");
		addVersion("e0703n.nrf.xml", SourceType.BurmeseAnya, new[] { "uBf/vd4TenEO5I00YLCQfZMwxDo=" }, 7, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// Anya/5. Vaṃsa-gantha-saṅgaho/3. Sāsanavaṃsappadīpikā.pdf: placeholders for 186-187, which the scan lacks; its text breaks
		// off mid-sentence at the foot of 185, before the press notice.
		addSourceVersions("e0702n.nrf.xml", SourceType.BurmeseAnya, "m+5v4AG4s4WbEQEpPQ/ggwDpaT8=");
		addVersion("e0702n.nrf.xml", SourceType.BurmeseAnya, new[] { "jhjEF3U+5MZM12s8GX7BWa31sg0=" }, 16, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// Anya/6. Byākaraṇa gantha-saṅgaho/14a. Bālāvatāra gaṇṭhipadatthavinicchayasāra (Vol-1).pdf (e0813n volume 1)
		addSourceVersions("e0813n.nrf.xml", SourceType.BurmeseAnya, "rK2criZgOVrqHKFKu9vgKyCYt8Y=");
		// Anya/6. Byākaraṇa gantha-saṅgaho/14b. Bālāvatāra gaṇṭhipadatthavinicchayasāra (Vol-2).pdf (e0813n volume 2): the
		// original scan, its repaired copy, and the copy SharePoint had by 2026-12-15 (bBhy…), print 1 at PDF 33 in both.
		addVolumeSourceVersions("e0813n.nrf.xml", SourceType.BurmeseAnya, 2, "2SPnZE1BbY8ZleBOrVCALD/1Yhg=");
		addVolumeVersion("e0813n.nrf.xml", SourceType.BurmeseAnya, 2, new[] { "rxRN4wHckH93esplANU/OzBwSRc=", "bBhySsq+hAHOfRbOymAlCr7yKPE=" }, 33);
		// Anya/6. Byākaraṇa gantha-saṅgaho/4. Saddanītippakaraṇaṃ (dhātumālā).pdf
		addSourceVersions("e0804n.nrf.xml", SourceType.BurmeseAnya, "zI/GF7EHnBfbh6SfcvqvJptCPX8=");
		addVersion("e0804n.nrf.xml", SourceType.BurmeseAnya, new[] { "bXLU2EihugNPUJUiGrCsLY6Ggbs=" }, 8, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// Anya/6. Byākaraṇa gantha-saṅgaho/7. Moggallānapañcikā.pdf: drops PDF 215, a second scan of print 211.
		addSourceVersions("e0806n.nrf.xml", SourceType.BurmeseAnya, "iayaVpuAY67Ss5khklv4I8LH1T8=");
		addVersion("e0806n.nrf.xml", SourceType.BurmeseAnya, new[] { "5HiS/3nQmpYUs/i2wawFgX6/D/A=" }, 4, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// Anya/7. Nīti-gantha-saṅgaho/10. Cāṇakyanīti.pdf: the repaired file is built from a better scan (about 229 dpi,
		// against 140), with a placeholder for print 58, which that scan lacks. It replaces the old scan at this path.
		addSourceVersions("e1008n.nrf.xml", SourceType.BurmeseAnya, "3aalkvanTXDnTKpCnfW8T+AZffo=");
		addVersion("e1008n.nrf.xml", SourceType.BurmeseAnya, new[] { "XKHEG/MaMiKyQ6M0OARe9i2K950=" }, 6, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// Anya/7. Nīti-gantha-saṅgaho/3. Sūrassatinīti.pdf. The scan also lacks print 5 (text). The first repaired copy
		// (2026-11-26) missed that; the rebuild (2026-12-07) has a placeholder for it.
		addSourceVersions("e1007n.nrf.xml", SourceType.BurmeseAnya, "LyVwC68Wq3AeHnx2dIliFNh8NUc=");
		addVersion("e1007n.nrf.xml", SourceType.BurmeseAnya, new[] { "1jgw5eeJxPGZlzLrY/lo5UjK0xo=" }, 10, missingPages: new[] { 5 }, extraPagesAfter: null, pageOverrides: null);
		addVersion("e1007n.nrf.xml", SourceType.BurmeseAnya, new[] { "Mxi2qBqMWpYskTMoYXlPvQooL+4=" }, 10, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// Anya/7. Nīti-gantha-saṅgaho/5. Dhammanīti.pdf: a placeholder for print 134, which the scan lacks.
		addSourceVersions("e1003n.nrf.xml", SourceType.BurmeseAnya, "7IseusqIc8xkm/IYREu4UNhUIU0=");
		addVersion("e1003n.nrf.xml", SourceType.BurmeseAnya, new[] { "Fk0z7TYxKCpmSLmQROuVEF4t/Rc=" }, 3, missingPages: null, extraPagesAfter: null, pageOverrides: null);
		// Volume PDFs (#546), repaired 2026-12-13 with placeholders after the last page before each gap, so each
		// volume keeps its start page and the repaired file lists no missing pages.
		// 1957 Jātaka-aṭṭhakathā-5.pdf: placeholders for print 5.76-5.77 (PDF 80-81). s0514a1, later in the same PDF,
		// moves two pages.
		addVolumeSourceVersions("s0513a4.att.xml", SourceType.Burmese1957, 5, "r8SQYHu0zMVrBYdTgZWvsIpFo5w=");
		addVolumeVersion("s0513a4.att.xml", SourceType.Burmese1957, 5, new[] { "ZuEK6c72G7PQ4v3c7lVVQGK4XsM=" }, 5);
		addSourceVersions("s0514a1.att.xml", SourceType.Burmese1957, "r8SQYHu0zMVrBYdTgZWvsIpFo5w=");
		addVersion("s0514a1.att.xml", SourceType.Burmese1957, new[] { "ZuEK6c72G7PQ4v3c7lVVQGK4XsM=" }, 5);
		// 1957 Paṭisambhidāmagga-aṭṭhakathā-2.pdf: placeholders for print 90-91 (PDF 96-97) and the blank 324 (PDF 330), before the index.
		addVolumeSourceVersions("s0517a.att.xml", SourceType.Burmese1957, 2, "5UAL9wz5KEYHbAGYSnqg58PAzuc=");
		// Two builds with the same pages, both uploaded 2026-12-14: the first (324 as a missing page), then the rebuild
		// (324 as a blank page), which replaced it.
		addVolumeVersion("s0517a.att.xml", SourceType.Burmese1957, 2, new[] { "NWYENH4ylTvJgz1j43fqKuqsbuI=", "h7mUuoUgYcdUtCYGuHHbEgSJNNU=" }, 7);
		// 1957 Vimativinodanī-ṭīkā-2.pdf: placeholders for the blank print 66, 82 and 270 (PDF 83, 99, 287).
		addVolumeSourceVersions("vin07t.nrf.xml", SourceType.Burmese1957, 2, "8cRar8An2c2428Me63y0ykY6XZE=");
		addVolumeVersion("vin07t.nrf.xml", SourceType.Burmese1957, 2, new[] { "7UqmyPPp5l8YD8RCkYRcloZWy98=" }, 18);
		// Anya/2. Saṅgāyana-puccha vissajjanā/2. Majjhimanikāya (Pu-Vi)_Vol 2.pdf: a placeholder for the blank print 144 (PDF 156).
		addVolumeSourceVersions("e0902n.nrf.xml", SourceType.BurmeseAnya, 2, "K/8vhEs4CZ3RceR+4r3Sr5qgeyU=");
		addVolumeVersion("e0902n.nrf.xml", SourceType.BurmeseAnya, 2, new[] { "InYBTdB36+cKnaAmYcmwP+KQxVU=" }, 13);
		// Anya/2. Saṅgāyana-puccha vissajjanā/4. Aṅguttaranikāya (Pu-Vi)_Vol 2.pdf: placeholders for print 36-37 (PDF 44-45)
		// and 136-137 (PDF 144-145).
		addVolumeSourceVersions("e0904n.nrf.xml", SourceType.BurmeseAnya, 2, "Sk3+31thOEj02sBCTDBxs489590=");
		addVolumeVersion("e0904n.nrf.xml", SourceType.BurmeseAnya, 2, new[] { "QC8p4z6BcIlASSnhYTxYhm/FCcw=" }, 9);
		// 1957 Vinayalankara Tika - 2.pdf, split 2026-12-13 into one printed page per PDF page (#1167): 229 → 458 pages,
		// print 1 at PDF 12. The two-up original keeps print 1 at the right half of PDF 6.
		addVolumeSourceVersions("vin08t.nrf.xml", SourceType.Burmese1957, 2, "GxjwE4+pLej0tF9yKqCKGqKBJDI=");
		addVolumeVersion("vin08t.nrf.xml", SourceType.Burmese1957, 2, new[] { "IoC48HLEn/VIX/lGXDuNWHQh5Nc=" }, 12);
		// The last four 1957 two-page scans, split 2026-12-14 into one printed page per PDF page (#1167). The start page
		// is the right half of the spread holding print 1 [fsnow, 2026-12-01]; on the split copies each book's first and last
		// page were checked on screen 2026-12-14 [observed, fsnow]. A few
		// single pages near the front of vin12t, abh06t and abh07t stayed whole. The originals keep their two-up mappings.
		// vin08t vol. 1, Vinayalankara Tika Part - 1.pdf: 438 pages; the blank first and last halves were dropped.
		addSourceVersions("vin08t.nrf.xml", SourceType.Burmese1957, "6ypvPvopxAvmpi5DhNe0rqD/I4c=");
		addVersion("vin08t.nrf.xml", SourceType.Burmese1957, new[] { "74TyBRFMgakRf6dZE0kQNpv91pk=" }, 7);
		// Pacityadiyojanapali-1-2.pdf: 786 pages. Print 1-655 run straight through PDF 49-703; 408 and 546, missing
		// from the original, are scanned blank pages here [observed, fsnow checking on screen, 2026-12-14].
		addSourceVersions("vin12t.nrf.xml", SourceType.Burmese1957, "tVT47LilktY/UrgqGmjISdt3GD4=");
		addVersion("vin12t.nrf.xml", SourceType.Burmese1957, new[] { "LpAWPeBo26IIBxJtVpLxFud59cY=" }, 49);
		// Abhidhammavatara etc..pdf: 499 pages. Each of abh06t's four texts runs straight through, the later three
		// each after two contents pages (#1205): print 1-186 at PDF 13-198, 1-160 at 201-360, 1-100 at 363-462 and
		// 1-34 at 465-498 [observed, fsnow checking each start and end on screen, 2026-12-14]. The two-up original
		// has no per-text mapping: only print 1 of the first text opens right on it.
		addSourceVersions("abh06t.nrf.xml", SourceType.Burmese1957, "siTuduhn/+cRuzlhbIo+o1wHx+g=");
		addVersion("abh06t.nrf.xml", SourceType.Burmese1957, new[] { "aaUK7dwc8gBaXa34l4K0T9+inQQ=" }, 13);
		addDivision("abh06t.nrf.xml", SourceType.Burmese1957, "abh06t_2", 201);
		addDivision("abh06t.nrf.xml", SourceType.Burmese1957, "abh06t_3", 363);
		addDivision("abh06t.nrf.xml", SourceType.Burmese1957, "abh06t_4", 465);
		// Tika-Abhidhammatthasangaho.pdf: 325 pages.
		addSourceVersions("abh07t.nrf.xml", SourceType.Burmese1957, "dSTfpiHAXHXdk6YqjwqTDB7gr00=");
		addVersion("abh07t.nrf.xml", SourceType.Burmese1957, new[] { "uIYQWGI7EEe50iU6s783Brg1sQ4=" }, 21);
	}

	private void addSource(string filename, SourceType sourceType, int pageStart, string path,
		int[]? missingPages = null, PageEdition pageEdition = PageEdition.Myanmar, int[]? extraPagesAfter = null,
		Dictionary<int, int>? pageOverrides = null)
	{
		if (!sourcesMap.TryGetValue(filename, out var d))
		{
			d = new Dictionary<SourceType, Source>();
			sourcesMap[filename] = d;
		}
		d[sourceType] = new Source(sourceType, pageStart, path, missingPages, pageEdition, extraPagesAfter, pageOverrides);
	}

	/// <summary>
	/// The versions of a book's PDF that its <see cref="addSource"/> mapping fits, by SharePoint
	/// <c>quickXorHash</c>. Needed only once the book also has an <see cref="addVersion"/> entry: a file whose
	/// version is not listed gets the latest mapping, so every version the addSource mapping was measured
	/// against (and any older copy with the same pages) must be listed here, or a reader with that copy
	/// cached would get the newer mapping. The app logs each PDF's hash when it opens one ("PDF version …").
	/// Call after the book's addSource. (#1136)
	/// </summary>
	private void addSourceVersions(string filename, SourceType sourceType, params string[] quickXorHashes)
	{
		var main = GetSource(filename, sourceType)
			?? throw new InvalidOperationException($"addSourceVersions for {filename} {sourceType} before its addSource");
		main.AddVersion(quickXorHashes, main, latest: false);
	}

	/// <summary>
	/// A later version of a book's PDF whose pages differ from the earlier versions', with its own mapping,
	/// by SharePoint <c>quickXorHash</c>. The last one listed for a book is its latest mapping, which any
	/// version with no mapping of its own gets: [fsnow, 2026-11-26] "If there is a newer file we don't
	/// have a mapping for, we will use the latest." Call after the book's addSource and addSourceVersions,
	/// oldest version first. (#1136)
	/// </summary>
	private void addVersion(string filename, SourceType sourceType, string[] quickXorHashes, int pageStart,
		int[]? missingPages = null, int[]? extraPagesAfter = null, Dictionary<int, int>? pageOverrides = null)
	{
		var main = GetSource(filename, sourceType)
			?? throw new InvalidOperationException($"addVersion for {filename} {sourceType} before its addSource");
		main.AddVersion(quickXorHashes,
			new Source(sourceType, pageStart, main.Path, missingPages, main.PageEdition, extraPagesAfter, pageOverrides),
			latest: true);
	}

	/// <summary>
	/// A volume of a book whose page numbers start over in each volume, with its own PDF and mapping. Page markers
	/// spell such a page "2.0120", volume 2 page 120, and View Source opens the mapping for the page's volume; a
	/// volume with no entry here gets the book's own mapping. vin01a's volume 2 is a PDF of its own; abh08t's
	/// volumes 0 and 1 share the book's PDF, so only its volume 2 has an entry. Call after the book's addSource. (#546)
	/// </summary>
	private void addVolume(string filename, SourceType sourceType, int volume, int pageStart, string path,
		int[]? missingPages = null, int[]? extraPagesAfter = null, Dictionary<int, int>? pageOverrides = null)
	{
		var main = GetSource(filename, sourceType)
			?? throw new InvalidOperationException($"addVolume for {filename} {sourceType} before its addSource");
		main.AddVolume(volume,
			new Source(sourceType, pageStart, path, missingPages, main.PageEdition, extraPagesAfter, pageOverrides));
	}

	/// <summary>
	/// A volume of a book that has no scan: View Source opens a placeholder page while the reader is in it, rather
	/// than another volume's PDF at the same page number. (#546)
	/// </summary>
	private void addVolumeWithoutScan(string filename, SourceType sourceType, int volume)
	{
		var main = GetSource(filename, sourceType)
			?? throw new InvalidOperationException($"addVolumeWithoutScan for {filename} {sourceType} before its addSource");
		main.AddVolume(volume, null);
	}

	/// <summary>
	/// <see cref="addSourceVersions"/> for a volume's own PDF (<see cref="addVolume"/>). Call after the addVolume.
	/// </summary>
	private void addVolumeSourceVersions(string filename, SourceType sourceType, int volume, params string[] quickXorHashes)
	{
		var vol = VolumeSource(filename, sourceType, volume);
		vol.AddVersion(quickXorHashes, vol, latest: false);
	}

	/// <summary>
	/// <see cref="addVersion"/> for a volume's own PDF (<see cref="addVolume"/>). Call after the addVolume and its
	/// addVolumeSourceVersions, oldest version first.
	/// </summary>
	private void addVolumeVersion(string filename, SourceType sourceType, int volume, string[] quickXorHashes,
		int pageStart, int[]? missingPages = null, int[]? extraPagesAfter = null, Dictionary<int, int>? pageOverrides = null)
	{
		var vol = VolumeSource(filename, sourceType, volume);
		vol.AddVersion(quickXorHashes,
			new Source(sourceType, pageStart, vol.Path, missingPages, vol.PageEdition, extraPagesAfter, pageOverrides),
			latest: true);
	}

	private Source VolumeSource(string filename, SourceType sourceType, int volume) =>
		GetSource(filename, sourceType) is { } main && main.Volumes.TryGetValue(volume, out var vol) && vol != null
			? vol
			: throw new InvalidOperationException($"No addVolume for {filename} {sourceType} volume {volume}");

	/// <summary>
	/// A text inside a book, held in a <c>&lt;div type="book"&gt;</c> with this id, whose page numbers start over at 1
	/// within the volume, with its own mapping. The book's PDF unless <paramref name="path"/> names another. The
	/// reader's page markers say which div each page is in, so View Source opens this mapping for pages in this text;
	/// a text with no entry gets its volume's mapping. Call after the book's addSource. (#1205)
	/// </summary>
	private void addDivision(string filename, SourceType sourceType, string division, int pageStart, string? path = null,
		int[]? missingPages = null, int[]? extraPagesAfter = null, Dictionary<int, int>? pageOverrides = null)
	{
		var main = GetSource(filename, sourceType)
			?? throw new InvalidOperationException($"addDivision for {filename} {sourceType} before its addSource");
		main.AddDivision(division,
			new Source(sourceType, pageStart, path ?? main.Path, missingPages, main.PageEdition, extraPagesAfter, pageOverrides));
	}

	/// <summary>
	/// A text inside a book (<see cref="addDivision"/>) that has no scan: View Source opens a placeholder page while
	/// the reader is in it, rather than another text's page with the same number. (#1205)
	/// </summary>
	private void addDivisionWithoutScan(string filename, SourceType sourceType, string division)
	{
		var main = GetSource(filename, sourceType)
			?? throw new InvalidOperationException($"addDivisionWithoutScan for {filename} {sourceType} before its addSource");
		main.AddDivision(division, null);
	}

	/// <summary>
	/// A text inside a book (<see cref="addDivision"/>) that the book's own mapping fits, as abh09t's second text, the
	/// one its scan holds. Listing it says the mapping was checked for it; a later text with no entry at all gets the
	/// book's mapping too, but the local API warns that the page shown is probably wrong. (#1205)
	/// </summary>
	private void addDivisionUsingBookMapping(string filename, SourceType sourceType, string division)
	{
		var main = GetSource(filename, sourceType)
			?? throw new InvalidOperationException($"addDivisionUsingBookMapping for {filename} {sourceType} before its addSource");
		main.AddDivision(division, main);
	}

	/// <summary><see cref="addSourceVersions"/> for a text's mapping (<see cref="addDivision"/>). Call after the addDivision.</summary>
	private void addDivisionSourceVersions(string filename, SourceType sourceType, string division, params string[] quickXorHashes)
	{
		var div = DivisionSource(filename, sourceType, division);
		div.AddVersion(quickXorHashes, div, latest: false);
	}

	/// <summary>
	/// <see cref="addVersion"/> for a text's mapping (<see cref="addDivision"/>). Call after the addDivision and its
	/// addDivisionSourceVersions, oldest version first.
	/// </summary>
	private void addDivisionVersion(string filename, SourceType sourceType, string division, string[] quickXorHashes,
		int pageStart, int[]? missingPages = null, int[]? extraPagesAfter = null, Dictionary<int, int>? pageOverrides = null)
	{
		var div = DivisionSource(filename, sourceType, division);
		div.AddVersion(quickXorHashes,
			new Source(sourceType, pageStart, div.Path, missingPages, div.PageEdition, extraPagesAfter, pageOverrides),
			latest: true);
	}

	private Source DivisionSource(string filename, SourceType sourceType, string division) =>
		GetSource(filename, sourceType) is { } main && main.Divisions.TryGetValue(division, out var div) && div != null
			? div
			: throw new InvalidOperationException($"No addDivision for {filename} {sourceType} division {division}");

	public Source? GetSource(string filename, SourceType sourceType)
	{
		if (sourcesMap.TryGetValue(filename, out var d) && d.TryGetValue(sourceType, out var source))
			return source;
		return null;
	}

	/// <summary>
	/// Every book mapped to the PDF at <paramref name="path"/>, in book-list order, by the book's own mapping or a
	/// volume's (#546). Many PDFs hold several books: the 1957 Anguttara Ekaka–Catukka scan holds s0401m and
	/// s0402m1–3. (#1188)
	/// </summary>
	public IReadOnlyList<string> BooksWithPdf(string path)
	{
		var result = new List<string>();
		foreach (var book in Books.Inst)
			if (sourcesMap.TryGetValue(book.FileName, out var d)
				&& d.Values.SelectMany(s => s.AllPdfs).Any(s => string.Equals(s.Path, path, System.StringComparison.OrdinalIgnoreCase)))
				result.Add(book.FileName);
		return result;
	}

	/// <summary>
	/// The spelling a mapped PDF path has here, matched ignoring case, or null when no book is mapped to it.
	/// SharePoint looks paths up ignoring case, so a path typed in another case names the same file. (#1188)
	/// </summary>
	public string? MappedPdfPath(string path)
	{
		foreach (var d in sourcesMap.Values)
			foreach (var s in d.Values.SelectMany(s => s.AllPdfs))
				if (string.Equals(s.Path, path, System.StringComparison.OrdinalIgnoreCase))
					return s.Path;
		return null;
	}

	/// <summary>Which edition a source PDF is from. Each has a row in <see cref="editions"/>.</summary>
	public enum SourceType
	{
		Burmese1957,
		// The Visuddhimagga ṭīkā and nidānakathā, printed in 1960 and kept in the Anya folder (#1279)
		Burmese1960,
		Burmese2010,
		VriPrint,
		// The one PDF of an Anya (extra-canonical) text, in _Source/01 - Burmese-CST/Anya, a sibling of the dated
		// editions' folders (#418). The Visuddhimagga PDFs there are listed by year instead (#1279).
		BurmeseAnya,
		Burmese2014,
		Burmese2024
	}

	/// <summary>
	/// An edition's names. <paramref name="Label"/> is the short name, which the Local API takes in lower case;
	/// <paramref name="MenuLabel"/> is its item in the book toolbar's Sources menu; <paramref name="PaneTitle"/> is
	/// the PDF pane's title before its PDF loads. In an edition printed over several years, a book shows its own PDF's
	/// year instead (<see cref="printYears"/>).
	/// </summary>
	private sealed record Edition(SourceType Type, string Label, string MenuLabel, string PaneTitle);

	/// <summary>
	/// The source editions, in the order a book lists them: the Sources menu, the local API's default source, and
	/// View Source (a book's first) and View Second Source. To add an edition, add its <see cref="SourceType"/> and
	/// its row here, then map its PDFs with addSource; a book lists the editions it is mapped to. [fsnow, 2026-12-22]
	/// "Can we change how the menu works so that it is driven off of config only?" (#1255)
	/// <para>[fsnow, 2026-12-17] "1957 should be first in the list", and the long menu names (#1214).</para>
	/// </summary>
	private static readonly Edition[] editions =
	{
		new(SourceType.Burmese1957, "1957", "1957 Cha\u1E6D\u1E6Dha Sa\u1E45g\u0101yana (Myanmar)", "Burmese 1957"),
		new(SourceType.Burmese1960, "1960", "1960 Cha\u1E6D\u1E6Dha Sa\u1E45g\u0101yana (Myanmar)", "Burmese 1960"),
		new(SourceType.Burmese2010, "2010", "2010 Cha\u1E6D\u1E6Dha Sa\u1E45g\u0101yana (Myanmar)", "Burmese 2010"),
		new(SourceType.Burmese2014, "2014", "2014-2016 Cha\u1E6D\u1E6Dha Sa\u1E45g\u0101yana (Myanmar)", "Burmese 2014-2016"),
		new(SourceType.Burmese2024, "2024", "2024-2025 Cha\u1E6D\u1E6Dha Sa\u1E45g\u0101yana (Myanmar)", "Burmese 2024-2025"),
		new(SourceType.VriPrint, "VRI", "VRI print", "VRI Print"),
		new(SourceType.BurmeseAnya, "PDF", "Myanmar print", "Source PDF"),
	};

	private static Edition EditionOf(SourceType sourceType) =>
		Array.Find(editions, e => e.Type == sourceType)
			?? throw new ArgumentOutOfRangeException(nameof(sourceType), sourceType, "No row in Sources.editions");

	/// <summary>Every edition, in display order.</summary>
	public static IReadOnlyList<SourceType> AllSourceTypes { get; } = Array.ConvertAll(editions, e => e.Type);

	/// <summary>
	/// The source editions available for a book, in display order. Empty if the book has no source PDF.
	/// The book toolbar's Sources menu lists one item per entry (labelled via <see cref="GetSourceMenuLabel"/>).
	/// </summary>
	public IReadOnlyList<SourceType> GetAvailableSources(string filename)
	{
		if (!sourcesMap.TryGetValue(filename, out var d))
			return System.Array.Empty<SourceType>();
		var result = new List<SourceType>();
		foreach (var e in editions)
			if (d.ContainsKey(e.Type))
				result.Add(e.Type);
		return result;
	}

	/// <summary>
	/// The source's name in the book toolbar's Sources menu (#1214): the edition's, or for a PDF with a year of its
	/// own (<see cref="Source.PrintYear"/>), that year's. (#1279)
	/// </summary>
	public static string GetSourceMenuLabel(string filename, SourceType sourceType) =>
		PrintYearOf(filename, sourceType) is int year
			? $"{year} Cha\u1E6D\u1E6Dha Sa\u1E45g\u0101yana (Myanmar)"
			: EditionOf(sourceType).MenuLabel;

	/// <summary>
	/// The source's short name in a PDF tab's title: its print year, or the edition's short name. The local API's
	/// name for the source is <see cref="GetSourceLabel"/>. (#1279)
	/// </summary>
	public static string GetSourceTabLabel(string filename, SourceType sourceType) =>
		PrintYearOf(filename, sourceType)?.ToString() ?? GetSourceLabel(sourceType);

	// A book's volumes are all of one year, so the first PDF's year is the book's.
	private static int? PrintYearOf(string filename, SourceType sourceType) => Inst.GetSource(filename, sourceType)?.PrintYear;

	/// <summary>Short name for a source type ("1957", "PDF"): the Local API's source names, there in lower case.</summary>
	public static string GetSourceLabel(SourceType sourceType) => EditionOf(sourceType).Label;

	/// <summary>The PDF pane's title for a book's source, until the PDF's own name is known.</summary>
	public static string GetSourcePaneTitle(string filename, SourceType sourceType) =>
		PrintYearOf(filename, sourceType) is int year ? $"Burmese {year}" : EditionOf(sourceType).PaneTitle;

	/// <summary>The source type with this short name, in any case, or null.</summary>
	public static SourceType? FindSourceType(string label) =>
		Array.Find(editions, e => string.Equals(e.Label, label.Trim(), StringComparison.OrdinalIgnoreCase))?.Type;

	public class Source
	{
		public Source(SourceType sourceType, int pageStart, string path, int[]? missingPages = null,
			PageEdition pageEdition = PageEdition.Myanmar, int[]? extraPagesAfter = null,
			IReadOnlyDictionary<int, int>? pageOverrides = null)
		{
			PageOverrides = pageOverrides ?? new Dictionary<int, int>();
			ExtraPagesAfter = extraPagesAfter ?? Array.Empty<int>();
			PageEdition = pageEdition;
			SourceType = sourceType;
			PageStart = pageStart;
			Path = path;
			MissingPages = missingPages ?? Array.Empty<int>();
		}

		/// <summary>
		/// Relative path within SharePoint's _Source folder.
		/// Use with ISharePointService.GetPdfAsync().
		/// </summary>
		public string Path { get; set; }

		public SourceType SourceType { get; set; }

		/// <summary>
		/// The year this PDF was printed, for an edition printed over several years; null for the others, whose name
		/// has the year. (#1279)
		/// </summary>
		public int? PrintYear => printYears.TryGetValue(Path, out var year) ? year : null;

		/// <summary>
		/// The page numbering whose page numbers are this PDF's printed pages: what <see cref="PageStart"/>,
		/// <see cref="MissingPages"/> and <see cref="PdfPageFor"/> count in. Myanmar for every book except
		/// three Sīhaḷa books (e1203, e1205, e1209), which have no Myanmar page markers and are
		/// mapped by their ed="O" pages. (#1100)
		/// </summary>
		public PageEdition PageEdition { get; }

		public int PageStart { get; set; }

		/// <summary>
		/// Print page numbers that exist in the printed volume but have NO page in this PDF — pages
		/// the scanner passed over. Ascending. (#540) Mostly blank pages, but not always: the 1957
		/// Netti scan (s0519m) lacks print pages 156-157, which carry text.
		///
		/// <para>Without this, one skipped page throws off every page after it, and the error accumulates:
		/// s0402a has blanks at 68 and 248, so Tikanipāta landed one page late and Catukkanipāta two.</para>
		///
		/// <para>PER PDF, not per book. The seed values were derived from gaps in the XML page-break
		/// markers — a blank page has no text, so it leaves no marker AND nothing to scan — but the
		/// scanning was done by a different group within VRI from the one that produced the texts, so
		/// the two Burmese editions may well skip different pages. Correct an entry when QA finds an
		/// off-by-one; do not assume the paired edition needs the same correction.</para>
		/// </summary>
		public int[] MissingPages { get; set; }

		/// <summary>
		/// The counterpart of <see cref="MissingPages"/>: one entry per EXTRA page in this PDF, giving the
		/// print page it follows. Every print page after it opens one PDF page later. Ascending; a value may
		/// repeat. The 1957 abh03m8 scan runs 93, 94, 95, 94, 95, 96, so its entry is { 95, 95 }: print pages
		/// 94 and 95 open their first copies and 96 onward open two pages later.
		/// </summary>
		public int[] ExtraPagesAfter { get; set; }

		/// <summary>
		/// Print page → PDF page, for pages the scan holds out of order, which no count of missing and
		/// extra pages can place. It wins over the computed page and moves only the pages it names. The
		/// 1957 vin13t scan runs 44, 45, 48, 47, 49 (46 absent), so its entry is { 47 → 61, 48 → 60 }.
		/// If the PDF itself is reordered, the reordered version gets an addVersion entry without this one,
		/// and the scan it replaced keeps this one (#1136).
		/// </summary>
		public IReadOnlyDictionary<int, int> PageOverrides { get; }

		private readonly Dictionary<string, Source> versions = new();
		private Source? latest;

		/// <summary>
		/// The mapping for each listed version of this PDF, by SharePoint <c>quickXorHash</c>: this one for the
		/// versions in <c>addSourceVersions</c>, and each <c>addVersion</c> entry's own. (#1136)
		/// </summary>
		public IReadOnlyDictionary<string, Source> Versions => versions;

		/// <summary>The mapping a version with none of its own gets: the last addVersion entry, or this one.</summary>
		public Source Latest => latest ?? this;

		private readonly Dictionary<int, Source?> volumes = new();

		/// <summary>
		/// The volumes of the book with a mapping of their own, by volume number (#546): a volume whose page
		/// numbers start over, in a PDF of its own. A null entry is a volume with no scan. A volume not listed
		/// uses this mapping. Only the book's own Source has volumes; a volume's Source has none.
		/// </summary>
		public IReadOnlyDictionary<int, Source?> Volumes => volumes;

		/// <summary>
		/// The mapping for a page in this volume: the volume's own, if it has one, otherwise this one. Null for a
		/// volume with no scan. A null volume (the page has no volume number) gets this one. (#546)
		/// </summary>
		public Source? ForVolume(int? volume) =>
			volume is int v && volumes.TryGetValue(v, out var mapping) ? mapping : this;

		private readonly Dictionary<string, Source?> divisions = new();

		/// <summary>
		/// The texts of the book whose mapping has been checked, by the id of the <c>&lt;div type="book"&gt;</c> that
		/// holds each (#1205): a text whose page numbers start over inside one volume, as abh02t's second text does. An
		/// entry is the text's own mapping, this one (the book's mapping fits it), or null (no scan). A text not listed
		/// uses the mapping for its volume. Only the book's own Source has divisions.
		/// </summary>
		public IReadOnlyDictionary<string, Source?> Divisions => divisions;

		/// <summary>
		/// The mapping for a page: its text's own (<see cref="Divisions"/>), if it has one, otherwise its volume's
		/// (<see cref="ForVolume"/>). Null when that text or volume has no scan. (#1205)
		/// </summary>
		public Source? ForPage(int? volume, string? division) =>
			division != null && divisions.TryGetValue(division, out var mapping) ? mapping : ForVolume(volume);

		/// <summary>This mapping and each volume's and text's, one per mapping of a PDF the book has.</summary>
		public IEnumerable<Source> AllPdfs =>
			volumes.Values.OfType<Source>().Concat(divisions.Values.OfType<Source>())
				.Where(s => !ReferenceEquals(s, this)).Prepend(this);

		internal void AddVolume(int volume, Source? mapping)
		{
			if (!volumes.TryAdd(volume, mapping))
				throw new InvalidOperationException($"Two mappings for volume {volume} of {Path}");
		}

		internal void AddDivision(string division, Source? mapping)
		{
			if (!divisions.TryAdd(division, mapping))
				throw new InvalidOperationException($"Two mappings for division {division} of {Path}");
		}

		internal void AddVersion(IEnumerable<string> quickXorHashes, Source mapping, bool latest)
		{
			foreach (var hash in quickXorHashes)
				if (!versions.TryAdd(hash, mapping))
					throw new InvalidOperationException($"Two mappings for version {hash} of {Path}");
			if (latest)
				this.latest = mapping;
		}

		/// <summary>
		/// The mapping for the version of the PDF with this hash: its own, if it is listed, otherwise the
		/// latest. A null hash (the version could not be read) also gets the latest.
		/// </summary>
		public Source ForVersion(string? quickXorHash) =>
			quickXorHash != null && versions.TryGetValue(quickXorHash, out var v) ? v : Latest;

		/// <summary>
		/// PDF page for a printed page number, accounting for pages absent from the scan and pages
		/// the scan holds twice. This is the mapping of the PDF version this Source describes; for the
		/// version on disk, call <see cref="ForVersion"/> first.
		/// </summary>
		public int PdfPageFor(int printPage)
		{
			if (PageOverrides.TryGetValue(printPage, out int overridden))
				return overridden;
			int skipped = 0;
			foreach (int p in MissingPages)
			{
				if (p >= printPage) break;   // MissingPages is ascending
				skipped++;
			}
			int extra = 0;
			foreach (int p in ExtraPagesAfter)
			{
				if (p >= printPage) break;   // ExtraPagesAfter is ascending
				extra++;
			}
			int pdfPage = PageStart + (printPage - 1) - skipped + extra;
			return pdfPage < 1 ? 1 : pdfPage;
		}
	}
}
