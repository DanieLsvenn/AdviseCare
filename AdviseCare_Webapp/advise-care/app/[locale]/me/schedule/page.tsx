import { AdvisorSchedule } from "@/components/advisor/advisor-schedule";

// The student's week of meet-ups with their advisors (MEETUPSCHEDULES and pending MEETUPREQUESTS), Monday to Friday, 08:30-18:00 Vietnam time
export default function StudentSchedulePage() {
  return <AdvisorSchedule audience="student" />;
}
